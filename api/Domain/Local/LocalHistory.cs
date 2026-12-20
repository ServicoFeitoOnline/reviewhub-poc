namespace ReviewHub.Domain;

internal static class LocalHistory
{
    private static readonly ReviewActor Ana = new("ana", "Ana Martins", false);
    private static readonly ReviewActor Bruno = new("bruno", "Bruno Costa", false);
    private static readonly ReviewActor Rafael = new("rafa", "Rafael Souza", true);
    private static readonly TimeSpan RequestDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan DecisionDelay = TimeSpan.FromMinutes(5);

    internal static IReadOnlyList<Review> Create(DateTimeOffset now)
    {
        Review FromBranch(int id, string project, string branch, TimeSpan age)
        {
            LocalReviews.BranchPlan plan = LocalReviews.PlanFor(branch);
            ReviewActor actor = plan.AuthorId == Ana.Id ? Ana : Bruno;
            return LocalReviews.Open(id, project, branch, plan.Title, actor, plan.Rules, now - age);
        }

        return
        [
            FromBranch(42, "api", "feat/desconto-progressivo", TimeSpan.FromMinutes(2)),
            FromBranch(41, "portal", "feat/desconto-no-carrinho", TimeSpan.FromMinutes(12)),
            LocalReviews.Open(40, "pedidos", "feat/status-entrega", "Atualizar status de entrega",
                Ana, [], now.AddMinutes(-28)),
            RequestImport(LocalReviews.Open(39, "mobile", "feat/catalogo", "Importar catálogo de produtos",
                Bruno, [RuleIds.Dependency], now.AddMinutes(-45)),
                "O fornecedor ainda envia o catálogo no formato antigo. Peço uma exceção para esta última importação."),
            FromBranch(38, "api", "fix/exibicao-do-total", TimeSpan.FromMinutes(72)),
            LocalReviews.Open(37, "portal", "fix/clientes-ativos", "Corrigir filtro de clientes ativos",
                Bruno, [], now.AddMinutes(-130)),
            FromBranch(36, "pedidos", "feat/dados-do-cliente", TimeSpan.FromDays(1)),
            FromBranch(35, "mobile", "fix/total-por-quantidade", TimeSpan.FromHours(27)),
            FromBranch(34, "api", "feat/descontos-por-faixa", TimeSpan.FromDays(2)),
            LocalReviews.Open(33, "portal", "feat/ultima-compra", "Exibir dados da última compra",
                Bruno, [], now.AddHours(-51)),
            LocalReviews.Open(32, "mobile", "fix/ordenacao-por-data", "Corrigir ordenação por data",
                Ana, [], now.AddDays(-3)),
            RequestImport(FromBranch(31, "pedidos", "feat/importacao-de-pedidos", TimeSpan.FromHours(75)),
                "Precisamos ler os pedidos do fornecedor antes da migração para o novo formato."),
            FromBranch(30, "api", "refactor/calculo-do-frete", TimeSpan.FromDays(4)),
            IgnoreWarning(FromBranch(29, "portal", "refactor/validacao-cpf", TimeSpan.FromDays(5))),
            LocalReviews.Open(28, "pedidos", "feat/saldo-estoque", "Consultar saldo do estoque",
                Ana, [], now.AddHours(-123)),
            AcceptException(LocalReviews.Open(27, "api", "feat/consulta-desconto",
                "Exibir desconto na consulta de pedidos", Ana, [RuleIds.Architecture], now.AddDays(-6)))
        ];
    }

    private static Review RequestImport(Review review, string reason) =>
        ReviewWorkflow.Apply(review, Bruno, ReviewAction.Request, "dependency", reason, review.Updated + RequestDelay);

    private static Review IgnoreWarning(Review review)
    {
        Review result = ReviewWorkflow.Apply(review, Bruno, ReviewAction.Ignore, "duplicate",
            "A equipe vai unificar a validação no próximo ajuste do cadastro.", review.Updated + RequestDelay);
        result.History.Add(new ReviewEvent(result.Updated, ReviewWorkflow.SystemActor,
            $"E-mail ao líder técnico registrado. {Bruno.Name} ignorou o aviso no commit {result.Sha}.",
            EventKind.Email));
        return result;
    }

    private static Review AcceptException(Review review)
    {
        Review requested = ReviewWorkflow.Apply(review, Ana, ReviewAction.Request, "architecture",
            "O domínio já calcula o desconto. O controller apenas exibe o valor.", review.Updated + RequestDelay);
        return ReviewWorkflow.Apply(requested, Rafael, ReviewAction.Accept, "architecture",
            "Conferi o trecho. O cálculo permanece no domínio.", requested.Updated + DecisionDelay);
    }
}
