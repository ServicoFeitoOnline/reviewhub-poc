using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal static class CatalogoRegras
{
    internal static IReadOnlyList<DefinicaoRegra> Definicoes { get; } =
    [
        new(CodigosRegra.Compilacao, "Compilação", OrigemVerificacao.CI, true,
            "O projeto precisa compilar sem erros."),
        new(CodigosRegra.Teste, "Testes obrigatórios", OrigemVerificacao.CI, true,
            "Todos os testes da pipeline devem passar."),
        new(CodigosRegra.Dependencia, "Dependências", OrigemVerificacao.CI, true,
            "Recuse bibliotecas que constam na lista de restrições do projeto."),
        new(CodigosRegra.Formatacao, "Formatação", OrigemVerificacao.CI, false,
            "Verifique a formatação definida pelo repositório."),
        new(CodigosRegra.Arquitetura, "Responsabilidade das camadas", OrigemVerificacao.IA, true,
            "Descreva as responsabilidades das camadas e as dependências proibidas neste projeto."),
        new(CodigosRegra.TesteAusente, "Cobertura de testes", OrigemVerificacao.IA, false,
            "Sinalize mudanças de comportamento sem teste unitário correspondente. Indique a entrada, o resultado esperado e qual caso não está coberto nas alterações."),
        new(CodigosRegra.Negocio, "Regra de negócio", OrigemVerificacao.IA, false,
            "Descreva a regra de negócio do projeto, os casos de aplicação e o resultado esperado."),
        new(CodigosRegra.Regressao, "Risco de regressão", OrigemVerificacao.IA, false,
            "Sinalize comportamentos existentes que a alteração pode quebrar."),
        new(CodigosRegra.Clareza, "Legibilidade", OrigemVerificacao.IA, false,
            "Identifique nomes pouco claros que dificultem a leitura da regra de negócio."),
        new(CodigosRegra.Duplicacao, "Duplicação", OrigemVerificacao.IA, false,
            "Aponte lógica de negócio repetida que possa divergir em futuras alterações.")
    ];

    public static DefinicaoRegra Obter(string codigo) => Definicoes.Single(regra => regra.Codigo == codigo);

    public static bool PermiteBloqueioPorIa(string codigo) => codigo == CodigosRegra.Arquitetura;

    public static EstadoRevisao NivelDaFalha(DefinicaoRegra regra)
    {
        if (!regra.Bloqueante) return EstadoRevisao.Aviso;
        if (regra.Origem == OrigemVerificacao.IA && !PermiteBloqueioPorIa(regra.Codigo))
            return EstadoRevisao.Aviso;

        return EstadoRevisao.Bloqueado;
    }

    public static bool ExigeConfiguracao(string codigo) =>
        codigo is CodigosRegra.Arquitetura or CodigosRegra.Negocio;

    public static List<RegraProjeto> ParaProjeto(string projetoId) =>
        Definicoes.Select(regra => new RegraProjeto
        {
            ProjetoId = projetoId,
            Codigo = regra.Codigo,
            Descricao = regra.Descricao,
            Ativa = !ExigeConfiguracao(regra.Codigo)
        }).ToList();
}
