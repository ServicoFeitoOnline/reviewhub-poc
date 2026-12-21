using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Local;

internal static class HistoricoLocal
{
    private static readonly AutorRevisao Ana = new("ana", "Ana Martins", false);
    private static readonly AutorRevisao Bruno = new("bruno", "Bruno Costa", false);
    private static readonly AutorRevisao Rafael = new("rafa", "Rafael Souza", true);

    private static readonly TimeSpan TempoAteSolicitacao = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan TempoAteDecisao = TimeSpan.FromMinutes(5);

    internal static IReadOnlyList<Revisao> Criar(DateTimeOffset agora)
    {
        Revisao CriarPorBranch(int id, string projeto, string branch, TimeSpan tempoDecorrido)
        {
            RevisoesLocais.CenarioBranch cenario = RevisoesLocais.ObterCenario(branch);
            AutorRevisao autor = cenario.AutorId == Ana.Id ? Ana : Bruno;
            DateTimeOffset abertura = agora - tempoDecorrido;

            return RevisoesLocais.Abrir(id, projeto, branch, cenario.Titulo, autor, cenario.Regras, abertura);
        }

        Revisao catalogo = RevisoesLocais.Abrir(
            39,
            "mobile",
            "feat/catalogo",
            "Importar catálogo de produtos",
            Bruno,
            [CodigosRegra.Dependencia],
            agora.AddMinutes(-45));

        Revisao importacao = CriarPorBranch(31, "pedidos", "feat/importacao-de-pedidos", TimeSpan.FromHours(75));
        Revisao validacaoCpf = CriarPorBranch(29, "portal", "refactor/validacao-cpf", TimeSpan.FromDays(5));

        Revisao consultaDesconto = RevisoesLocais.Abrir(
            27,
            "api",
            "feat/consulta-desconto",
            "Exibir desconto na consulta de pedidos",
            Ana,
            [CodigosRegra.Arquitetura],
            agora.AddDays(-6));

        return
        [
            CriarPorBranch(42, "api", "feat/desconto-progressivo", TimeSpan.FromMinutes(2)),
            CriarPorBranch(41, "portal", "feat/desconto-no-carrinho", TimeSpan.FromMinutes(12)),
            RevisoesLocais.Abrir(
                40, "pedidos", "feat/status-entrega",
                "Atualizar status de entrega", Ana, [], agora.AddMinutes(-28)),
            SolicitarExcecaoDeImportacao(
                catalogo,
                "O fornecedor ainda envia o catálogo no formato antigo. Peço uma exceção para esta última importação."),

            CriarPorBranch(38, "api", "fix/exibicao-do-total", TimeSpan.FromMinutes(72)),
            RevisoesLocais.Abrir(
                37, "portal", "fix/clientes-ativos",
                "Corrigir filtro de clientes ativos", Bruno, [], agora.AddMinutes(-130)),
            CriarPorBranch(36, "pedidos", "feat/dados-do-cliente", TimeSpan.FromDays(1)),
            CriarPorBranch(35, "mobile", "fix/total-por-quantidade", TimeSpan.FromHours(27)),
            CriarPorBranch(34, "api", "feat/descontos-por-faixa", TimeSpan.FromDays(2)),

            RevisoesLocais.Abrir(
                33, "portal", "feat/ultima-compra",
                "Exibir dados da última compra", Bruno, [], agora.AddHours(-51)),
            RevisoesLocais.Abrir(
                32, "mobile", "fix/ordenacao-por-data",
                "Corrigir ordenação por data", Ana, [], agora.AddDays(-3)),
            SolicitarExcecaoDeImportacao(
                importacao,
                "Precisamos ler os pedidos do fornecedor antes da migração para o novo formato."),
            CriarPorBranch(30, "api", "refactor/calculo-do-frete", TimeSpan.FromDays(4)),
            IgnorarAviso(validacaoCpf),
            RevisoesLocais.Abrir(
                28, "pedidos", "feat/saldo-estoque",
                "Consultar saldo do estoque", Ana, [], agora.AddHours(-123)),
            AceitarExcecao(consultaDesconto)
        ];
    }

    private static Revisao SolicitarExcecaoDeImportacao(Revisao revisao, string motivo)
    {
        return FluxoRevisao.Aplicar(
            revisao,
            Bruno,
            AcaoRevisao.Solicitar,
            "dependency",
            motivo,
            revisao.AtualizadoEm + TempoAteSolicitacao);
    }

    private static Revisao IgnorarAviso(Revisao revisao)
    {
        Revisao resultado = FluxoRevisao.Aplicar(
            revisao,
            Bruno,
            AcaoRevisao.Ignorar,
            "duplicate",
            "A equipe vai unificar a validação no próximo ajuste do cadastro.",
            revisao.AtualizadoEm + TempoAteSolicitacao);

        resultado.Historico.Add(new EventoRevisao(
            resultado.AtualizadoEm,
            FluxoRevisao.AutorSistema,
            $"E-mail ao líder técnico registrado. {Bruno.Nome} ignorou o aviso no commit {resultado.Sha}.",
            TipoEvento.Email));

        return resultado;
    }

    private static Revisao AceitarExcecao(Revisao revisao)
    {
        Revisao solicitada = FluxoRevisao.Aplicar(
            revisao,
            Ana,
            AcaoRevisao.Solicitar,
            "architecture",
            "O domínio já calcula o desconto. O controller apenas exibe o valor.",
            revisao.AtualizadoEm + TempoAteSolicitacao);

        return FluxoRevisao.Aplicar(
            solicitada,
            Rafael,
            AcaoRevisao.Aceitar,
            "architecture",
            "Conferi o trecho. O cálculo permanece no domínio.",
            solicitada.AtualizadoEm + TempoAteDecisao);
    }
}
