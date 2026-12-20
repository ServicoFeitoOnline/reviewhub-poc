namespace ReviewHub.Domain;

public sealed record ReviewBranch(string Branch, string Title, string AuthorId);

// O catálogo atende apenas revisões locais. PRs externos recebem os resultados das integrações.
public static class LocalReviews
{
    public const int MaxTitleLength = 120;
    private const int ShortShaLength = 7;
    private const string DefaultTarget = "main";

    internal sealed record BranchPlan(string Branch, string Title, string AuthorId, params string[] Rules);

    private static readonly BranchPlan[] Catalog =
    [
        new("feat/resumo-do-pedido", "Atualizar resumo do pedido", "ana"),
        new("fix/limite-da-promocao", "Revisar limite da promoção", "bruno", RuleIds.Test),
        new("feat/desconto-no-carrinho", "Validar desconto no carrinho", "bruno", RuleIds.MissingTest),
        new("feat/desconto-progressivo", "Ajustar cálculo de desconto progressivo", "ana", RuleIds.Architecture),
        new("fix/exibicao-do-total", "Ajustar exibição do total do pedido", "ana", RuleIds.Format),
        new("feat/percentual-da-campanha", "Atualizar percentual da campanha", "bruno", RuleIds.Business),
        new("feat/dados-do-cliente", "Atualizar dados do cliente", "ana", LocalFindings.Interrupted),
        new("feat/descontos-por-faixa", "Calcular descontos por faixa de preço", "ana",
            RuleIds.Dependency, RuleIds.MissingTest),
        new("feat/importacao-de-pedidos", "Importar pedidos por planilha", "bruno", RuleIds.Dependency),
        new("fix/total-por-quantidade", "Recalcular total após alterar quantidades", "bruno", RuleIds.Regression),
        new("refactor/calculo-do-frete", "Revisar cálculo do frete", "ana", RuleIds.Clarity),
        new("refactor/validacao-cpf", "Padronizar validação de CPF", "bruno", RuleIds.Duplicate),
        new("refactor/estrutura-de-pedidos", "Reorganizar arquivos de pedidos", "ana", RuleIds.Build)
    ];

    public static IReadOnlyList<ReviewBranch> Branches { get; } =
        Catalog.Select(plan => new ReviewBranch(plan.Branch, plan.Title, plan.AuthorId)).ToArray();

    public static IReadOnlyList<Review> Seed(DateTimeOffset now) => LocalHistory.Create(now);

    public static Review Create(
        int id, string projectId, string branch, string title, ReviewActor author,
        IReadOnlySet<string> enabledRules, DateTimeOffset now)
    {
        BranchPlan plan = PlanFor(branch);
        if (author.Id != plan.AuthorId)
        {
            throw new DomainException("O solicitante não é o autor desta branch.");
        }
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaxTitleLength)
        {
            throw new DomainException($"Informe um título com até {MaxTitleLength} caracteres.");
        }

        IEnumerable<string> active = plan.Rules.Where(rule =>
            rule == LocalFindings.Interrupted || enabledRules.Contains(rule));
        return Open(id, projectId, branch, title, author, active, now);
    }

    internal static BranchPlan PlanFor(string branch) =>
        Catalog.SingleOrDefault(item => item.Branch == branch)
        ?? throw new DomainException("A branch escolhida não está disponível.");

    internal static Review Open(
        int id, string projectId, string branch, string title, ReviewActor author,
        IEnumerable<string> rules, DateTimeOffset now)
    {
        List<Finding> checks = LocalFindings.ForProject(projectId, rules);
        return ReviewWorkflow.Create(id, projectId, author, title, branch, DefaultTarget, NewSha(), checks, now);
    }

    internal static string NewSha(string? previous = null)
    {
        string sha;
        do
        {
            sha = Guid.NewGuid().ToString("N")[..ShortShaLength];
        }
        while (sha == previous);
        return sha;
    }

    internal static List<Finding> Resolve(Review review, Finding finding)
    {
        List<Finding> remaining = review.Checks.Where(check => check.Id != finding.Id).ToList();
        if (!remaining.Any(check => check.Source == finding.Source))
        {
            remaining.Add(LocalFindings.Passed(finding.Source));
        }
        return remaining;
    }
}
