using ReviewHub.Domain;
using ReviewHub.Integrations;

namespace ReviewHub.Data;

public sealed class Project
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public required string Tech { get; set; }
    public required string Platform { get; init; }
    public required string Repository { get; init; }
    public required string Pipeline { get; set; }
    public required string LeadEmail { get; set; }
    public bool Local { get; init; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public List<ProjectRule> Rules { get; init; } = [];
    public RepositoryTarget Target => new(Id, Platform, Repository);
}

public sealed class ProjectRule
{
    public required string ProjectId { get; init; }
    public required string Code { get; init; }
    public required string Description { get; set; }
    public bool Enabled { get; set; } = true;
    public RuleDefinition Definition => RuleCatalog.Get(Code);
}

public sealed record RuleDefinition(
    string Code, string Title, CheckSource Source, bool Blocking, string Description);

public static class RuleCatalog
{
    internal static IReadOnlyList<RuleDefinition> Definitions { get; } =
    [
        new(RuleIds.Build, "Compilação", CheckSource.CI, true, "O projeto precisa compilar sem erros."),
        new(RuleIds.Test, "Testes obrigatórios", CheckSource.CI, true, "Todos os testes da pipeline devem passar."),
        new(RuleIds.Dependency, "Dependências", CheckSource.CI, true, "Recuse bibliotecas que constam na lista de restrições do projeto."),
        new(RuleIds.Format, "Formatação", CheckSource.CI, false, "Verifique a formatação definida pelo repositório."),
        new(RuleIds.Architecture, "Responsabilidade das camadas", CheckSource.IA, true, "O cálculo de desconto deve ficar no domínio ou no serviço de pedidos. Não calcule descontos no controller ou na tela."),
        new(RuleIds.MissingTest, "Cobertura de testes", CheckSource.IA, false, "Sinalize mudanças de comportamento sem teste unitário correspondente. Indique a entrada, o resultado esperado e qual caso não está coberto nas alterações."),
        new(RuleIds.Business, "Regra de negócio", CheckSource.IA, false, "Verifique se o percentual de desconto corresponde à campanha vigente. Em caso de dúvida, peça confirmação."),
        new(RuleIds.Regression, "Risco de regressão", CheckSource.IA, false, "Sinalize comportamentos existentes que a alteração pode quebrar."),
        new(RuleIds.Clarity, "Legibilidade", CheckSource.IA, false, "Identifique nomes pouco claros que dificultem a leitura da regra de negócio."),
        new(RuleIds.Duplicate, "Duplicação", CheckSource.IA, false, "Aponte lógica de negócio repetida que possa divergir em futuras alterações.")
    ];

    public static RuleDefinition Get(string code) => Definitions.Single(rule => rule.Code == code);

    public static List<ProjectRule> ForProject(string projectId) =>
        Definitions.Select(rule => new ProjectRule
        {
            ProjectId = projectId, Code = rule.Code, Description = rule.Description
        }).ToList();
}
