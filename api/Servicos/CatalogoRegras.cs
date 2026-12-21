using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal static class CatalogoRegras
{
    internal static IReadOnlyList<DefinicaoRegra> Definicoes { get; } =
    [
        new(CodigosRegra.Compilacao, "Compilação", OrigemVerificacao.CI, Bloqueante: true,
            "O projeto precisa compilar sem erros."),

        new(CodigosRegra.Teste, "Testes obrigatórios", OrigemVerificacao.CI, Bloqueante: true,
            "Todos os testes da pipeline devem passar."),

        new(CodigosRegra.Dependencia, "Dependências", OrigemVerificacao.CI, Bloqueante: true,
            "Recuse bibliotecas que constam na lista de restrições do projeto."),

        new(CodigosRegra.Formatacao, "Formatação", OrigemVerificacao.CI, Bloqueante: false,
            "Verifique a formatação definida pelo repositório."),

        new(CodigosRegra.Arquitetura, "Responsabilidade das camadas", OrigemVerificacao.IA, Bloqueante: true,
            "Descreva as responsabilidades das camadas e as dependências proibidas neste projeto."),

        new(CodigosRegra.TesteAusente, "Cobertura de testes", OrigemVerificacao.IA, Bloqueante: false,
            "Sinalize mudanças de comportamento sem teste unitário correspondente. " +
            "Indique a entrada, o resultado esperado e qual caso não está coberto nas alterações."),

        new(CodigosRegra.Negocio, "Regra de negócio", OrigemVerificacao.IA, Bloqueante: false,
            "Descreva a regra de negócio do projeto, os casos de aplicação e o resultado esperado."),

        new(CodigosRegra.Regressao, "Risco de regressão", OrigemVerificacao.IA, Bloqueante: false,
            "Sinalize comportamentos existentes que a alteração pode quebrar."),

        new(CodigosRegra.Clareza, "Legibilidade", OrigemVerificacao.IA, Bloqueante: false,
            "Identifique nomes pouco claros que dificultem a leitura da regra de negócio."),

        new(CodigosRegra.Duplicacao, "Duplicação", OrigemVerificacao.IA, Bloqueante: false,
            "Aponte lógica de negócio repetida que possa divergir em futuras alterações.")
    ];

    public static DefinicaoRegra Obter(string codigo)
    {
        return Definicoes.Single(regra => regra.Codigo == codigo);
    }

    public static bool PermiteBloqueioPorIa(string codigo)
    {
        return codigo == CodigosRegra.Arquitetura;
    }

    public static EstadoRevisao NivelDaFalha(DefinicaoRegra regra)
    {
        if (!regra.Bloqueante)
        {
            return EstadoRevisao.Aviso;
        }

        if (regra.Origem == OrigemVerificacao.IA && !PermiteBloqueioPorIa(regra.Codigo))
        {
            return EstadoRevisao.Aviso;
        }

        return EstadoRevisao.Bloqueado;
    }

    public static bool ExigeConfiguracao(string codigo)
    {
        return codigo is CodigosRegra.Arquitetura or CodigosRegra.Negocio;
    }

    public static List<RegraProjeto> ParaProjeto(string projetoId)
    {
        List<RegraProjeto> regras = [];

        foreach (DefinicaoRegra definicao in Definicoes)
        {
            RegraProjeto regra = new()
            {
                ProjetoId = projetoId,
                Codigo = definicao.Codigo,
                Descricao = definicao.Descricao,
                Ativa = !ExigeConfiguracao(definicao.Codigo)
            };

            regras.Add(regra);
        }

        return regras;
    }
}
