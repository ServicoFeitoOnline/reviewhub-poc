using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ReviewHub.Access;
using ReviewHub.Data;
using ReviewHub.Domain;
using ReviewHub.Integrations;

namespace ReviewHub.Reviews;

public sealed record CiResult(string Code, bool? Passed, string? Detail, string? File, int? Line, string? Suggestion);
public sealed record CiRun(int ExternalId, string Sha, long Run, List<CiResult> Results, List<string>? RelatedTests = null);

public static class Hooks
{
    private const int MinimumKeyLength = 32;
    private const string CiKeyHeader = "X-ReviewHub-Key";
    private const int MaxCiResults = 50;
    private const int MaxRelatedTests = 100;
    private const int TestNameLimit = 180;

    public static bool HasCiKey(IConfiguration configuration, string id) =>
        Key(configuration, id) is { Length: >= MinimumKeyLength };

    private static string? Key(IConfiguration configuration, string id) =>
        configuration[$"Integrations:Projects:{id}:CiKey"];

    public static async Task<IResult> Repository(string id, HttpRequest request,
        ReviewDb db, IRepositoryGateway gateway, CancellationToken token)
    {
        Project? project = await db.Projects.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && !p.Local, token);
        if (project is null || !gateway.IsConfigured(project.Target)) return Results.NotFound();
        using MemoryStream body = new();
        await request.Body.CopyToAsync(body, token);
        int? externalId = gateway.ReadWebhook(project.Target, request.Headers, body.ToArray());
        if (externalId is null) return Results.NoContent();

        db.Deliveries.Add(DeliveryJob.Sync(id, externalId.Value));
        await db.SaveChangesAsync(token);
        return Results.Accepted();
    }

    private static bool ValidKey(string id, HttpRequest request, IConfiguration configuration)
    {
        string? expected = Key(configuration, id);
        string supplied = request.Headers[CiKeyHeader].ToString();
        return expected is { Length: >= MinimumKeyLength } &&
            CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(supplied));
    }

    public static async Task<IResult> Gate(string id, int externalId, string sha, long run, HttpRequest request,
        IConfiguration configuration, ReviewDb db, CancellationToken token)
    {
        if (!ValidKey(id, request, configuration)) return Results.Unauthorized();
        string commit = RepositoryGateway.RequireSha(sha).ToLowerInvariant();
        PipelineReport? report = await db.Reports.FindAsync([id, externalId, commit], token);
        if (report is null) return Results.NotFound();
        if (report.Run != run) return Results.Conflict(new { allowMerge = false, state = "superseded" });

        ReviewRecord? row = await db.Reviews.AsNoTracking().SingleOrDefaultAsync(
            pr => pr.ProjectId == id && pr.ExternalId == externalId, token);
        ReviewState state = row is not null && row.Value.Sha == commit && row.AppliedRun == run
            ? row.Value.State : ReviewState.Pending;
        return Results.Ok(new { allowMerge = state == ReviewState.Approved, state, sha = commit, run });
    }

    public static async Task<IResult> Pipeline(string id, HttpRequest request,
        IConfiguration configuration, ReviewDb db, CancellationToken token)
    {
        if (!ValidKey(id, request, configuration)) return Results.Unauthorized();

        CiRun? run = await request.ReadFromJsonAsync<CiRun>(token);
        if (run is not { ExternalId: > 0, Run: > 0, Results.Count: > 0 and <= MaxCiResults } ||
            string.IsNullOrWhiteSpace(run.Sha))
            throw new DomainException("Informe o PR, SHA, número da execução e resultados da CI.");
        string sha = RepositoryGateway.RequireSha(run.Sha).ToLowerInvariant();

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(token);
        Project? project = await db.Projects.Include(p => p.Rules)
            .SingleOrDefaultAsync(p => p.Id == id && !p.Local, token);
        if (project is null) return Results.NotFound();
        // Execuções simultâneas do mesmo PR devem comparar a versão já gravada pela anterior.
        await db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtext({id}), {run.ExternalId})", token);
        PipelineReport? report = await db.Reports.FindAsync([id, run.ExternalId, sha], token);
        if (report is not null && report.Run >= run.Run) return Results.NoContent();

        List<Finding> checks = ValidateRun(project, run.Results);
        if (run.RelatedTests?.Count > MaxRelatedTests)
            throw new DomainException($"Informe no máximo {MaxRelatedTests} testes relacionados ao PR.");
        List<string> tests = (run.RelatedTests ?? []).Select(name =>
            Validation.Required(name, "o nome do teste", TestNameLimit)).Distinct().Order(StringComparer.Ordinal).ToList();
        if (report is null)
        {
            db.Reports.Add(new PipelineReport
            {
                ProjectId = id, ExternalId = run.ExternalId, Sha = sha, Run = run.Run, Checks = checks,
                RelatedTests = tests, TestContextRun = run.Run
            });
        }
        else
        {
            report.Checks = checks;
            if (!report.RelatedTests.SequenceEqual(tests)) report.TestContextRun = run.Run;
            report.RelatedTests = tests;
            report.Run = run.Run;
        }

        db.Deliveries.Add(DeliveryJob.Sync(id, run.ExternalId));
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return Results.Accepted();
    }

    private static List<Finding> ValidateRun(Project project, List<CiResult> results)
    {
        ProjectRule[] rules = project.Rules.Where(r => r.Enabled && r.Definition.Source == CheckSource.CI).ToArray();
        if (results.Any(r => r is null || r.Passed is null || string.IsNullOrWhiteSpace(r.Code)) ||
            results.Select(r => r.Code).Distinct().Count() != results.Count ||
            results.Any(r => !project.Rules.Any(rule => rule.Code == r.Code && rule.Definition.Source == CheckSource.CI)))
            throw new DomainException("A CI deve informar uma única vez cada regra conhecida e seu resultado.");

        List<Finding> checks = [];
        foreach (ProjectRule rule in rules)
        {
            CiResult result = results.SingleOrDefault(r => r.Code == rule.Code)
                ?? throw new DomainException($"Resultado ausente para {rule.Code}.");
            if (result.Passed == true) continue;
            if (result.Line is <= 0) throw new DomainException("Número de linha inválido.");
            string detail = Validation.Required(result.Detail, "o motivo da falha", Validation.RuleLimit);
            checks.Add(new Finding($"ci-{rule.Code}", CheckSource.CI,
                rule.Definition.Blocking ? ReviewState.Blocked : ReviewState.Warning,
                rule.Code, rule.Definition.Title, detail, Validation.Optional(result.File), result.Line,
                string.IsNullOrWhiteSpace(result.Suggestion) ? null :
                    Validation.Required(result.Suggestion, "a sugestão", Validation.RuleLimit)));
        }
        if (checks.Count == 0)
            checks.Add(new Finding("ci-ok", CheckSource.CI, ReviewState.Approved, "CI",
                "Verificações concluídas", $"A pipeline {project.Pipeline} concluiu as verificações do projeto."));
        return checks;
    }
}
