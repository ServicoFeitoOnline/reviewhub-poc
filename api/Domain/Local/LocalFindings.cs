namespace ReviewHub.Domain;

internal static class LocalFindings
{
    internal const string Interrupted = "IA";

    private sealed record ProjectFiles(
        string Entry, string Logic, string Tests, string Manifest, string Layer, string Target);

    private static ProjectFiles FilesFor(string projectId) => projectId switch
    {
        "api" => new("PedidosController.cs", "Pedido.cs", "PedidoTests.cs", "Consultivo.csproj",
            "controller", "domínio"),
        "portal" => new("carrinho.component.ts", "pedido.service.ts", "pedido.service.spec.ts", "package.json",
            "componente de tela", "serviço de pedidos"),
        "pedidos" => new("PedidosController.java", "Pedido.java", "PedidoTest.java", "pom.xml",
            "controller", "domínio"),
        "mobile" => new("carrinho.js", "pedido.js", "pedido.test.js", "package.json",
            "componente de tela", "serviço de pedidos"),
        _ => new("PedidosController", "Pedido", "PedidoTests", "Manifest", "controller", "domínio")
    };

    internal static List<Finding> ForProject(string projectId, IEnumerable<string> rules)
    {
        ProjectFiles files = FilesFor(projectId);
        List<Finding> findings = rules.Select(rule => Occurrence(rule, files)).ToList();
        foreach (CheckSource source in Enum.GetValues<CheckSource>())
        {
            if (!findings.Any(item => item.Source == source)) findings.Add(Passed(source));
        }
        return findings;
    }

    internal static Finding Passed(CheckSource source) => source == CheckSource.CI
        ? new("ci-ok", source, ReviewState.Approved, "CI", "Verificações concluídas",
            "O projeto passou nas verificações de compilação, testes e dependências.")
        : new("ai-ok", source, ReviewState.Approved, "IA", "Revisão concluída",
            "A IA não encontrou divergências nos trechos alterados.");

    private static Finding Occurrence(string rule, ProjectFiles files) => rule switch
    {
        RuleIds.Test => new("test", CheckSource.CI, ReviewState.Blocked, rule, "Teste obrigatório falhou",
            "Em uma compra de R$ 500, o teste esperava R$ 500 e recebeu R$ 450. O desconto só vale acima de R$ 500.",
            files.Tests, 42, "Aplique o desconto apenas se o total for maior que R$ 500 e execute os testes novamente."),

        RuleIds.MissingTest => new("missing", CheckSource.IA, ReviewState.Warning, rule,
            "Falta testar o limite da promoção",
            "Os testes cobrem compras de R$ 400 e R$ 600. Nenhum verifica o valor exato em que a condição muda.",
            files.Logic, 24, "Inclua um teste para uma compra de R$ 500. O total deve continuar em R$ 500."),

        RuleIds.Architecture => new("architecture", CheckSource.IA, ReviewState.Blocked, rule,
            "Cálculo fora da camada prevista",
            $"O {files.Layer} calcula o desconto. Outros fluxos podem deixar de aplicar a promoção.",
            files.Entry, 28, $"Mova o cálculo para o {files.Target} e use o resultado no {files.Layer}."),

        RuleIds.Format => new("format", CheckSource.CI, ReviewState.Warning, rule, "Indentação fora do padrão",
            "Esta linha usa dois espaços. O projeto adota quatro por nível de indentação.",
            files.Entry, 19, "Ajuste o recuo da linha para quatro espaços."),

        RuleIds.Business => new("business", CheckSource.IA, ReviewState.Warning, rule,
            "Percentual de desconto divergente",
            "A documentação da campanha prevê 10% de desconto, mas o código passou a aplicar 15%.",
            files.Logic, 32, "Confirme se a campanha mudou. Se mudou, atualize a documentação e os testes."),

        Interrupted => new("offline", CheckSource.IA, ReviewState.Pending, rule, "Revisão interrompida",
            "O serviço de IA não respondeu. A aprovação depende da conclusão desta análise.",
            Suggestion: "Tente executar a análise novamente."),

        RuleIds.Dependency => new("dependency", CheckSource.CI, ReviewState.Blocked, rule, "Dependência proibida",
            "A alteração inclui a biblioteca PlanilhaLegacy. O projeto restringe essa versão por falta de manutenção.",
            files.Manifest, 14, "Use a biblioteca de importação prevista pelo projeto ou justifique uma exceção."),

        RuleIds.Regression => new("regression", CheckSource.IA, ReviewState.Warning, rule,
            "O pedido pode perder o cupom",
            "Ao alterar a quantidade, o sistema recalcula o total sem considerar o cupom aplicado.",
            files.Logic, 58, "Teste uma compra com cupom, altere a quantidade e confira se o desconto permanece."),

        RuleIds.Clarity => new("clarity", CheckSource.IA, ReviewState.Warning, rule,
            "Nome de variável pouco claro",
            "A variável “f” guarda o custo do frete. O nome dificulta a leitura do cálculo.",
            files.Logic, 37, "Use o nome “valorFrete” para explicitar o propósito da variável."),

        RuleIds.Duplicate => new("duplicate", CheckSource.IA, ReviewState.Warning, rule,
            "Validação de CPF duplicada",
            "As rotinas de cadastro e de edição repetem a mesma validação. Elas podem divergir após uma alteração.",
            files.Entry, 63, "Extraia a validação para uma função compartilhada e use-a nas duas rotinas."),

        RuleIds.Build => new("build", CheckSource.CI, ReviewState.Blocked, rule, "Falha na compilação",
            "O caminho aponta para a pasta antiga. A compilação não encontrou o arquivo de pedidos.",
            files.Manifest, 8, "Atualize o caminho do arquivo e execute a compilação novamente."),

        _ => throw new DomainException("A verificação solicitada não está disponível.")
    };
}
