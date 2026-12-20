using Microsoft.EntityFrameworkCore;
using ReviewHub.Data;
using ReviewHub.Domain;
using ReviewHub.Integrations;

namespace ReviewHub.Delivery;

public sealed class RepositorySync(ReviewDb db, IRepositoryGateway gateway, ICodeReviewer ai)
{
    private static readonly Finding WaitingForPipeline = new(
        "ci-pending", CheckSource.CI, ReviewState.Pending, "CI",
        "Aguardando a pipeline", "A integração contínua ainda não informou o resultado deste commit.");

    private static readonly Finding WaitingForReview = new(
        "ai-pending", CheckSource.IA, ReviewState.Pending, "IA",
        "Aguardando revisão", "A análise das alterações pela IA ainda não foi concluída.");

    public async Task<DeliveryState> Execute(DeliveryJob job, Project project, CancellationToken token)
    {
        if (project.Local || job.ProjectId != project.Id || job.ExternalId is not int externalId)
        {
            throw new ProviderException("Projeto ou pull request inválido para integração.");
        }

        ReviewRecord? row = await db.Reviews.SingleOrDefaultAsync(
            item => item.ProjectId == project.Id && item.ExternalId == externalId, token);
        if (job.Kind == TaskType.Sync)
        {
            await Synchronize(project, externalId, row, token);
            return DeliveryState.Delivered;
        }

        if (row is null || row.Id != job.ReviewId || row.Value.Sha != job.Sha)
        {
            return DeliveryState.Superseded;
        }
        if (job.Kind == TaskType.Analyze)
        {
            return await Analyze(project, externalId, row, token);
        }
        if (job.Kind == TaskType.Status)
        {
            Review current = row.Value;
            await gateway.PublishAsync(project.Target, current.Sha, current.State, token, current.Branch);
            return DeliveryState.Delivered;
        }
        throw new ProviderException("Tipo de tarefa incompatível com o repositório.");
    }

    private async Task Synchronize(Project project, int externalId, ReviewRecord? row, CancellationToken token)
    {
        PullSnapshot pull = await gateway.FetchAsync(project.Target, externalId, token);
        Account author = await FindAuthor(project, pull.AuthorKey, row?.AuthorId, token);

        Review? previous = row?.Value;
        bool newCommit = previous is null || previous.Sha != pull.Sha;
        PipelineReport? report = await FindReport(project.Id, pull, token);
        List<Finding> checks = report is null ? [WaitingForPipeline] : [.. report.Checks];
        bool newContext = report is not null &&
            (newCommit || row?.AppliedRun is null || report.TestContextRun > row.AppliedRun);
        if (previous is null || newCommit || newContext)
        {
            checks.Add(WaitingForReview);
        }
        else
        {
            checks.AddRange(previous.Checks.Where(check => check.Source == CheckSource.IA));
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Review current;
        if (row is null)
        {
            current = ReviewWorkflow.Create(await db.NextReviewId(token), project.Id, author.Actor, pull.Title,
                pull.Branch, pull.Target, pull.Sha, checks, now, externalId, pull.Url);
            db.Reviews.Add(new ReviewRecord(current) { AppliedRun = report?.Run });
        }
        else
        {
            current = ReviewWorkflow.Revise(row.Value, pull.Sha, checks, now) with
            {
                Title = pull.Title.Trim(), Branch = pull.Branch, Target = pull.Target, Url = pull.Url
            };
            if (row.Value == current && row.AppliedRun == report?.Run) return;
            row.AppliedRun = report?.Run;
            row.Update(current);
        }

        if (newCommit || previous?.State != current.State)
        {
            db.Deliveries.Add(DeliveryJob.ForReview(current, TaskType.Status));
        }
        // A primeira execução da CI pode trazer cobertura já existente fora do diff.
        if (newContext)
        {
            db.Deliveries.Add(DeliveryJob.ForReview(current, TaskType.Analyze));
        }
    }

    private async Task<DeliveryState> Analyze(Project project, int externalId, ReviewRecord row, CancellationToken token)
    {
        if (row.Value.AiState != ReviewState.Pending) return DeliveryState.Superseded;

        PullSnapshot pull = await gateway.FetchAsync(project.Target, externalId, token);
        if (pull.Sha != row.Value.Sha)
        {
            db.Deliveries.Add(DeliveryJob.Sync(project.Id, externalId));
            return DeliveryState.Superseded;
        }

        await FindAuthor(project, pull.AuthorKey, row.AuthorId, token);
        PipelineReport? report = await FindReport(project.Id, pull, token);
        if (report is null) throw new ProviderException("A pipeline ainda não informou o resultado deste commit.");
        pull = pull with { RelatedTests = report.RelatedTests };
        List<ReviewInstruction> rules = project.Rules
            .Where(rule => rule.Enabled && rule.Definition.Source == CheckSource.IA)
            .Select(rule => new ReviewInstruction(rule.Code, rule.Description, rule.Definition.Blocking))
            .ToList();
        if (rules.Count == 0)
        {
            throw new ProviderException("O projeto não possui uma regra de IA ativa.");
        }
        List<Finding> findings = await ai.ReviewAsync(pull, rules, token);
        if (findings.Count == 0 || findings.Any(check => check.Source != CheckSource.IA))
        {
            throw new ProviderException("A análise não retornou um resultado válido.");
        }

        // Uma pipeline pode terminar enquanto o provedor de IA ainda está processando o diff.
        PipelineReport latest = await FindReport(project.Id, pull, token) ?? report;
        if (latest.Run != report.Run && !latest.RelatedTests.SequenceEqual(report.RelatedTests))
        {
            db.Deliveries.Add(DeliveryJob.ForReview(row.Value, TaskType.Analyze));
            return DeliveryState.Superseded;
        }
        List<Finding> checks = [.. latest.Checks];
        checks.AddRange(findings);
        Review updated = ReviewWorkflow.Revise(row.Value, pull.Sha, checks, DateTimeOffset.UtcNow);
        row.Update(updated);
        row.AppliedRun = latest.Run;
        db.Deliveries.Add(DeliveryJob.ForReview(updated, TaskType.Status));
        return DeliveryState.Delivered;
    }

    private async Task<PipelineReport?> FindReport(string projectId, PullSnapshot pull, CancellationToken token)
    {
        PipelineReport? report = await db.Reports.AsNoTracking().SingleOrDefaultAsync(
            item => item.ProjectId == projectId && item.ExternalId == pull.ExternalId && item.Sha == pull.Sha, token);
        if (report is not null && (report.Checks.Count == 0 || report.Checks.Any(check => check.Source != CheckSource.CI)))
        {
            throw new ProviderException("A pipeline enviou um resultado de origem inválida.");
        }
        return report;
    }

    private async Task<Account> FindAuthor(Project project, string authorKey, string? previousId, CancellationToken token)
    {
        string key = authorKey.ToLowerInvariant();
        IQueryable<Account> accounts = db.Accounts.AsNoTracking().Where(account => account.Active);
        List<Account> matches = project.Platform == "GitLab"
            ? await accounts.Where(a => a.GitLab != null && a.GitLab.ToLower() == key).ToListAsync(token)
            : await accounts.Where(a => a.Bitbucket != null && a.Bitbucket.ToLower() == key).ToListAsync(token);

        if (matches.Count != 1 || !matches[0].HasAccess(project.Id) || matches[0].Role == Role.Manager)
        {
            throw new ProviderException("Vincule o autor do PR a uma conta ativa com acesso de escrita ao projeto.");
        }
        if (previousId is not null && previousId != matches[0].Id)
        {
            throw new ProviderException("O autor do PR diverge da conta vinculada originalmente.");
        }
        return matches[0];
    }
}
