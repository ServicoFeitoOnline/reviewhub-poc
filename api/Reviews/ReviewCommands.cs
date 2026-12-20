using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ReviewHub.Access;
using ReviewHub.Data;
using ReviewHub.Domain;

namespace ReviewHub.Reviews;

public sealed record NewReview(string ProjectId, string Branch, string Title);
public sealed record Decision(int Version, string Sha, [property: JsonRequired] ReviewAction Action,
    string? FindingId, string? Reason);

public static class ReviewCommands
{
    public static async Task<IResult> Create(NewReview input, Session session, ReviewDb db, CancellationToken token)
    {
        Account current = session.Current;
        if (current.Role == Role.Manager || !current.HasAccess(input.ProjectId)) throw new ForbiddenException();

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(token);
        Project? project = await db.Projects.Include(p => p.Rules)
            .SingleOrDefaultAsync(p => p.Id == input.ProjectId && p.Local, token);
        if (project is null) throw new DomainException("Neste projeto os PRs chegam pela integração.");

        ReviewBranch branch = LocalReviews.Branches.FirstOrDefault(b => b.Branch == input.Branch)
            ?? throw new DomainException("Selecione uma branch válida.");
        Account? author = await db.Accounts.FindAsync([branch.AuthorId], token);
        if (author is null || !author.HasAccess(project.Id) || author.Role == Role.Manager ||
            (current.Role == Role.Author && current.Id != author.Id)) throw new ForbiddenException();

        HashSet<string> enabled = project.Rules.Where(r => r.Enabled).Select(r => r.Code).ToHashSet();
        Review review = LocalReviews.Create(await db.NextReviewId(token), project.Id, input.Branch,
            input.Title, author.Actor, enabled, DateTimeOffset.UtcNow);
        db.Reviews.Add(new ReviewRecord(review));
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return Results.Ok(new { review.Id });
    }

    public static async Task<IResult> Decide(int id, Decision input, Session session, ReviewDb db, CancellationToken token)
    {
        Account user = session.Current;
        ReviewRecord? row = await db.Reviews.FindAsync([id], token);
        if (row is null || !user.MaySee(row.Value)) return Results.NotFound();
        if (user.Role == Role.Manager) throw new ForbiddenException();
        if (row.Version != input.Version || row.Value.Sha != input.Sha) throw new StaleDataException();
        if (!ReviewWorkflow.Available(row.Value, user.Actor, input.FindingId).Contains(input.Action))
            throw new ForbiddenException();

        Review updated = ReviewWorkflow.Apply(row.Value, user.Actor, input.Action,
            input.FindingId, input.Reason, DateTimeOffset.UtcNow);
        if (input.Action == ReviewAction.Ignore)
        {
            Project project = await db.Projects.SingleAsync(p => p.Id == row.ProjectId, token);
            Finding finding = updated.Checks.Single(check => check.Id == input.FindingId);
            QueueNotice(db, project, updated, finding, user);
        }
        if (updated.ExternalId.HasValue && row.Value.State != updated.State)
            db.Deliveries.Add(DeliveryJob.ForReview(updated, TaskType.Status));

        row.Update(updated);
        await db.SaveChangesAsync(token);
        return Results.NoContent();
    }

    private static void QueueNotice(ReviewDb db, Project project, Review review, Finding finding, Account user)
    {
        string subject = $"{user.Name} ignorou o aviso {finding.Rule} no PR #{review.Id}.";
        string body = $"{project.Name} · {review.Title}\n{subject}\nCommit {review.Sha}\n{finding.Title}\n" +
            $"{finding.Reason ?? "Sem motivo informado."}\n{review.Url}";
        db.Deliveries.Add(new DeliveryJob
        {
            Kind = TaskType.Email, ProjectId = project.Id, ReviewId = review.Id, Sha = review.Sha,
            Recipient = project.LeadEmail, Body = body,
            State = project.Local ? DeliveryState.Local : DeliveryState.Waiting
        });
        review.History.Add(new ReviewEvent(review.Updated, ReviewWorkflow.SystemActor,
            $"E-mail ao líder técnico registrado. {subject}", EventKind.Email));
    }
}
