using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Local;

public sealed record BranchRevisao(string Branch, string Titulo, string AutorId);

// O catálogo atende apenas revisões locais. PRs externos recebem os resultados das integrações.
public static class RevisoesLocais
{
    public const int LimiteTitulo = 120;
    private const int TamanhoShaCurto = 7;
    private const string DestinoPadrao = "main";

    internal sealed record CenarioBranch(string Branch, string Titulo, string AutorId, params string[] Regras);

    private static readonly CenarioBranch[] Catalogo =
    [
        new("feat/resumo-do-pedido", "Atualizar resumo do pedido", "ana"),
        new("fix/limite-da-promocao", "Revisar limite da promoção", "bruno", CodigosRegra.Teste),
        new("feat/desconto-no-carrinho", "Validar desconto no carrinho", "bruno", CodigosRegra.TesteAusente),
        new("feat/desconto-progressivo", "Ajustar cálculo de desconto progressivo", "ana", CodigosRegra.Arquitetura),
        new("fix/exibicao-do-total", "Ajustar exibição do total do pedido", "ana", CodigosRegra.Formatacao),
        new("feat/percentual-da-campanha", "Atualizar percentual da campanha", "bruno", CodigosRegra.Negocio),
        new("feat/dados-do-cliente", "Atualizar dados do cliente", "ana", VerificacoesLocais.AnaliseInterrompida),
        new("refactor/remover-legado", "Remover validação obsoleta", "ana", RevisaoManual.Identificador),
        new("feat/descontos-por-faixa", "Calcular descontos por faixa de preço", "ana",
            CodigosRegra.Dependencia, CodigosRegra.TesteAusente),
        new("feat/importacao-de-pedidos", "Importar pedidos por planilha", "bruno", CodigosRegra.Dependencia),
        new("fix/total-por-quantidade", "Recalcular total após alterar quantidades", "bruno", CodigosRegra.Regressao),
        new("refactor/calculo-do-frete", "Revisar cálculo do frete", "ana", CodigosRegra.Clareza),
        new("refactor/validacao-cpf", "Padronizar validação de CPF", "bruno", CodigosRegra.Duplicacao),
        new("refactor/estrutura-de-pedidos", "Reorganizar arquivos de pedidos", "ana", CodigosRegra.Compilacao)
    ];

    public static IReadOnlyList<BranchRevisao> Branches { get; } = ListarBranches();

    private static IReadOnlyList<BranchRevisao> ListarBranches()
    {
        List<BranchRevisao> branches = [];
        foreach (CenarioBranch cenario in Catalogo)
        {
            branches.Add(new BranchRevisao(cenario.Branch, cenario.Titulo, cenario.AutorId));
        }

        return branches.ToArray();
    }

    public static IReadOnlyList<Revisao> CargaInicial(DateTimeOffset agora)
    {
        return HistoricoLocal.Criar(agora);
    }

    public static Revisao Criar(
        int id,
        string projetoId,
        string branch,
        string titulo,
        AutorRevisao autor,
        IReadOnlySet<string> regrasAtivas,
        DateTimeOffset agora)
    {
        CenarioBranch cenario = ObterCenario(branch);
        if (autor.Id != cenario.AutorId)
        {
            throw new RegraNegocioException("O solicitante não é o autor desta branch.");
        }

        if (string.IsNullOrWhiteSpace(titulo) || titulo.Trim().Length > LimiteTitulo)
        {
            throw new RegraNegocioException($"Informe um título com até {LimiteTitulo} caracteres.");
        }

        List<string> regrasAplicaveis = [];
        foreach (string regra in cenario.Regras)
        {
            bool falhaDeAnalise = regra is VerificacoesLocais.AnaliseInterrompida or RevisaoManual.Identificador;
            if (falhaDeAnalise || regrasAtivas.Contains(regra))
            {
                regrasAplicaveis.Add(regra);
            }
        }

        return Abrir(id, projetoId, branch, titulo, autor, regrasAplicaveis, agora);
    }

    internal static CenarioBranch ObterCenario(string branch)
    {
        foreach (CenarioBranch cenario in Catalogo)
        {
            if (cenario.Branch == branch)
            {
                return cenario;
            }
        }

        throw new RegraNegocioException("A branch escolhida não está disponível.");
    }

    internal static Revisao Abrir(
        int id,
        string projetoId,
        string branch,
        string titulo,
        AutorRevisao autor,
        IEnumerable<string> regras,
        DateTimeOffset agora)
    {
        List<Verificacao> verificacoes = VerificacoesLocais.GerarParaProjeto(projetoId, regras);

        return FluxoRevisao.Criar(
            id,
            projetoId,
            autor,
            titulo,
            branch,
            DestinoPadrao,
            NovoSha(),
            verificacoes,
            agora);
    }

    internal static string NovoSha(string? anterior = null)
    {
        string sha;
        do
        {
            sha = Guid.NewGuid().ToString("N")[..TamanhoShaCurto];
        }
        while (sha == anterior);

        return sha;
    }

    internal static List<Verificacao> Resolver(Revisao revisao, Verificacao verificacao)
    {
        List<Verificacao> restantes = [];
        bool mesmaOrigemTemOutrasVerificacoes = false;

        foreach (Verificacao item in revisao.Verificacoes)
        {
            if (item.Id == verificacao.Id)
            {
                continue;
            }

            restantes.Add(item);
            if (item.Origem == verificacao.Origem)
            {
                mesmaOrigemTemOutrasVerificacoes = true;
            }
        }

        if (!mesmaOrigemTemOutrasVerificacoes)
        {
            restantes.Add(VerificacoesLocais.Aprovacao(verificacao.Origem));
        }

        return restantes;
    }
}
