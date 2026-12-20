namespace ReviewHub.Domain;

public static class ReviewWorkflow
{
    public const int MaxReasonLength = 500;
    public const string SystemActor = "system";

    public static Review Create(
        int id, string projectId, ReviewActor author, string title, string branch, string target,
        string sha, List<Finding> checks, DateTimeOffset now, int? externalId = null, string? url = null)
    {
        if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(author.Id) ||
            string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(branch) || string.IsNullOrWhiteSpace(target))
        {
            throw new DomainException("Informe projeto, autor, título e branches do PR.");
        }

        List<Finding> results = ReviewResults.Validate(sha, checks);
        ReviewEvent opened = new(now, author.Id, $"Abriu o PR no commit {sha}.", EventKind.Commit);
        Review review = new(id, projectId, author.Id, title.Trim(), branch, target, sha, now,
            results, [opened], externalId, url);
        ReviewResults.Record(review);
        return review;
    }

    public static Review Revise(Review review, string sha, List<Finding> checks, DateTimeOffset now)
    {
        string change = review.Sha == sha ? $"Nova análise do commit {sha}." : $"Novo commit {sha}.";
        return Revise(review, sha, checks, now, SystemActor, change);
    }

    private static Review Revise(
        Review review, string sha, List<Finding> checks, DateTimeOffset now, string actorId, string change)
    {
        bool sameCommit = review.Sha == sha;
        List<Finding> results = ReviewResults.Validate(sha, checks, sameCommit ? review.Checks : []);
        if (sameCommit && results.Count == review.Checks.Count && results.All(review.Checks.Contains))
        {
            return review;
        }

        EventKind kind = sameCommit ? EventKind.Review : EventKind.Commit;
        ReviewEvent updated = new(now, actorId, change, kind);
        Review revised = review with
        {
            Sha = sha,
            Updated = now,
            Checks = results,
            History = [.. review.History, updated]
        };
        ReviewResults.Record(revised, sameCommit ? review : null);
        return revised;
    }

    // O mesmo conjunto de ações orienta a interface e valida cada comando recebido.
    public static IReadOnlyList<ReviewAction> Available(Review review, ReviewActor actor, string? findingId)
    {
        bool owner = actor.Id == review.AuthorId;
        bool local = review.ExternalId is null;
        if (findingId is null)
        {
            return local && owner ? [ReviewAction.Commit] : [];
        }

        Finding? finding = review.Checks.Find(item => item.Id == findingId);
        if (finding is null) return [];
        if (finding.Level == ReviewState.Pending)
        {
            return local && (owner || actor.IsAdmin) ? [ReviewAction.Retry] : [];
        }
        if (!owner)
        {
            return actor.IsAdmin && finding.Resolution == Resolution.Requested
                ? [ReviewAction.Accept, ReviewAction.Reject]
                : [];
        }

        if (finding.Level == ReviewState.Approved || finding.Resolution is Resolution.Ignored or Resolution.Accepted)
        {
            return [];
        }

        List<ReviewAction> actions = [];
        if (finding.Level == ReviewState.Warning) actions.Add(ReviewAction.Ignore);
        if (finding.Level == ReviewState.Blocked && finding.Resolution != Resolution.Requested)
        {
            actions.Add(ReviewAction.Request);
        }
        if (local) actions.Add(ReviewAction.Fix);
        return actions;
    }

    public static Review Apply(
        Review review, ReviewActor actor, ReviewAction action, string? findingId, string? reason, DateTimeOffset now)
    {
        if (!Available(review, actor, findingId).Contains(action))
        {
            throw new DomainException("Ação indisponível para este usuário ou para a situação atual do PR.");
        }

        if (action == ReviewAction.Commit)
        {
            string sha = LocalReviews.NewSha(review.Sha);
            return Revise(review, sha, review.Checks, now, actor.Id, $"Enviou o commit {sha}. Nova revisão iniciada.");
        }

        Finding finding = review.Checks.Single(item => item.Id == findingId);
        if (action is ReviewAction.Fix or ReviewAction.Retry)
        {
            bool retry = action == ReviewAction.Retry;
            string sha = retry ? review.Sha : LocalReviews.NewSha(review.Sha);
            string change = retry
                ? $"Reiniciou a análise de {finding.Source} no commit {sha}."
                : $"Enviou correção para {finding.Rule} no commit {sha}.";
            return Revise(review, sha, LocalReviews.Resolve(review, finding), now, actor.Id, change);
        }
        return Decide(review, actor, action, finding, reason, now);
    }

    private static Review Decide(
        Review review, ReviewActor actor, ReviewAction action, Finding finding, string? reason, DateTimeOffset now)
    {
        string? note = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (action == ReviewAction.Request && note is null)
        {
            throw new DomainException("Informe o motivo do pedido de exceção.");
        }
        if (note?.Length > MaxReasonLength)
        {
            throw new DomainException($"Use até {MaxReasonLength} caracteres no comentário.");
        }

        (Finding updated, string description) = action switch
        {
            ReviewAction.Request => (finding with { Resolution = Resolution.Requested, Reason = note, Decision = null },
                "Solicitou uma exceção"),
            ReviewAction.Accept => (finding with { Resolution = Resolution.Accepted, Decision = note },
                "Aprovou a exceção"),
            ReviewAction.Reject => (finding with { Resolution = Resolution.Rejected, Decision = note },
                "Recusou a exceção"),
            ReviewAction.Ignore => (finding with { Resolution = Resolution.Ignored, Reason = note },
                "Ignorou o aviso"),
            _ => throw new DomainException("Decisão inválida.")
        };

        EventKind kind = action == ReviewAction.Ignore ? EventKind.Warning : EventKind.Exception;
        string text = $"{description} · {finding.Rule} · {finding.Title} ({review.Sha}).";
        ReviewEvent decision = new(now, actor.Id, note is null ? text : $"{text} {note}", kind, action);
        Review result = review with
        {
            Checks = review.Checks.Select(item => item.Id == finding.Id ? updated : item).ToList(),
            History = [.. review.History, decision],
            Updated = now
        };
        ReviewResults.RecordApproval(result, review);
        return result;
    }
}
