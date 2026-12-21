using Microsoft.Extensions.Configuration;
using NSubstitute;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoSincronizacaoTests
{
    private const string ProjetoId = "pedidos";
    private const string Sha = "abcdef0123456789abcdef0123456789abcdef01";
    private const int IdExterno = 42;
    private const long ExecucaoInicial = 10;
    private static readonly DadosPullRequestDTO Pr = new(IdExterno, "Ajustar frete", "feat/frete", "main",
        Sha, "ana", "https://git.example.org/equipe/pedidos/-/merge_requests/42", "+ CalcularFrete();");
    private static readonly Verificacao CiAprovada = new("ci-ok", OrigemVerificacao.CI,
        EstadoRevisao.Aprovado, "CI", "Testes concluídos", "Todos os testes passaram.");

    private readonly Projeto projeto = new()
    {
        Id = ProjetoId,
        Nome = "Pedidos",
        Tecnologia = "C#",
        Plataforma = "GitLab",
        Repositorio = "equipe/pedidos",
        Pipeline = "GitLab CI",
        EmailResponsavel = "lider@example.org",
        Regras = CatalogoRegras.ParaProjeto(ProjetoId)
    };
    private readonly IIntegracaoGit git = Substitute.For<IIntegracaoGit>();
    private readonly ServicoSincronizacao sincronizacao;
    private readonly ServicoPipeline pipeline;
    private RegistroRevisao registro;
    private RelatorioPipeline relatorio = CriarRelatorio(ExecucaoInicial, Pr.Destino);

    public ServicoSincronizacaoTests()
    {
        Conta autora = new()
        {
            Id = Pr.ChaveAutor,
            Nome = "Ana",
            Email = "ana@example.org",
            Perfil = Perfil.Solicitante,
            ProjetosIds = [ProjetoId]
        };
        ServicoPermissoes permissoes = new();
        Verificacao iaAprovada = new("ai-ok", OrigemVerificacao.IA, EstadoRevisao.Aprovado,
            "IA", "Revisão concluída", "Nenhuma divergência.");
        Revisao aprovada = FluxoRevisao.Criar(1, ProjetoId, permissoes.ObterAutor(autora, ProjetoId), Pr.Titulo, Pr.Branch,
            Pr.Destino, Sha, [CiAprovada, iaAprovada], DateTimeOffset.UnixEpoch, IdExterno, Pr.Url);
        registro = new RegistroRevisao(aprovada) { ExecucaoAplicada = ExecucaoInicial };

        IRepositorioRevisoes revisoes = Substitute.For<IRepositorioRevisoes>();
        IRepositorioPipelines pipelines = Substitute.For<IRepositorioPipelines>();
        IRepositorioContas contas = Substitute.For<IRepositorioContas>();
        IRevisorCodigo revisor = Substitute.For<IRevisorCodigo>();
        revisoes.ObterPorIdExternoAsync(ProjetoId, IdExterno, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<RegistroRevisao?>(registro));
        pipelines.ObterAsync(ProjetoId, IdExterno, Sha, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<RelatorioPipeline?>(relatorio));
        contas.BuscarAutoresAsync(projeto.Plataforma, Pr.ChaveAutor, Arg.Any<CancellationToken>())
            .Returns(new List<Conta> { autora });
        revisor.RevisarAsync(Arg.Any<DadosPullRequestDTO>(), Arg.Any<IReadOnlyList<InstrucaoRevisaoDTO>>(),
            Arg.Any<CancellationToken>()).Returns(new List<OcorrenciaRevisaoDTO>());

        sincronizacao = new ServicoSincronizacao(revisoes, contas, pipelines, permissoes, git, revisor);
        pipeline = new ServicoPipeline(Substitute.For<IRepositorioProjetos>(), pipelines, revisoes,
            Substitute.For<IConfiguration>());
    }

    [Fact]
    public async Task TrocarDestinoNoMesmoCommit_ExigeNovaPipelineERevisaoAntesDoMerge()
    {
        Assert.True(await PodeIntegrarAsync());
        DadosPullRequestDTO alterado = Pr with { Destino = "release" };

        await SincronizarAsync(alterado);

        Assert.Equal(alterado.Destino, registro.Revisao.Destino);
        Assert.False(await PodeIntegrarAsync());
        Assert.Equal(EstadoRevisao.Pendente, SituacaoRevisao.Calcular(registro.Revisao).EstadoIa);

        relatorio = CriarRelatorio(ExecucaoInicial + 1, alterado.Destino);
        ResultadoEntregaDTO sincronizada = await SincronizarAsync(alterado);
        Assert.False(await PodeIntegrarAsync());
        Entrega analise = Assert.Single(sincronizada.Proximas, item => item.Tipo == TipoEntrega.Analise);

        await ExecutarAsync(analise);

        Assert.True(await PodeIntegrarAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("main")]
    public async Task TrocarDestinoNoMesmoCommit_DescartaPipelineAtrasadaSemDestinoCorreto(string? destino)
    {
        DadosPullRequestDTO alterado = Pr with { Destino = "release" };
        await SincronizarAsync(alterado);
        relatorio = CriarRelatorio(ExecucaoInicial + 1, destino);

        ResultadoEntregaDTO resultado = await SincronizarAsync(alterado);

        Assert.Null(registro.ExecucaoAplicada);
        Assert.DoesNotContain(resultado.Proximas, item => item.Tipo == TipoEntrega.Analise);
        Assert.False(await PodeIntegrarAsync());
    }

    [Fact]
    public async Task EncerrarEReabrirNoMesmoCommit_InvalidaAteAPipelineQueAindaNaoFoiAplicada()
    {
        relatorio = CriarRelatorio(ExecucaoInicial + 1, Pr.Destino);

        await SincronizarAsync(null);

        Assert.True(registro.Revisao.Encerrada);
        Assert.Equal(relatorio.Execucao, registro.Revisao.ExecucaoInvalidada);
        Assert.False(await PodeIntegrarAsync());

        ResultadoEntregaDTO reaberta = await SincronizarAsync(Pr);

        Assert.False(registro.Revisao.Encerrada);
        Assert.Null(registro.ExecucaoAplicada);
        Assert.DoesNotContain(reaberta.Proximas, item => item.Tipo == TipoEntrega.Analise);
        Assert.False(await PodeIntegrarAsync());
    }

    private Task<ResultadoEntregaDTO> SincronizarAsync(DadosPullRequestDTO? pr)
    {
        git.ObterAsync(Arg.Any<AlvoRepositorio>(), IdExterno, Arg.Any<CancellationToken>(), Arg.Any<bool>())
            .Returns(Task.FromResult(pr));
        return ExecutarAsync(FabricaEntregas.Sincronizar(ProjetoId, IdExterno));
    }

    private async Task<ResultadoEntregaDTO> ExecutarAsync(Entrega entrega)
    {
        ResultadoEntregaDTO resultado = await sincronizacao.ExecutarAsync(entrega, projeto, CancellationToken.None);
        if (resultado.Registro is not null) registro = resultado.Registro;
        return resultado;
    }

    private async Task<bool> PodeIntegrarAsync()
    {
        DecisaoPipelineDTO? decisao = await pipeline.ConsultarAsync(
            ProjetoId, IdExterno, Sha, relatorio.Execucao, CancellationToken.None);
        Assert.NotNull(decisao);
        return decisao.PodeIntegrar;
    }

    private static RelatorioPipeline CriarRelatorio(long execucao, string? destino) => new()
    {
        ProjetoId = ProjetoId,
        IdExterno = IdExterno,
        Sha = Sha,
        Destino = destino,
        Execucao = execucao,
        ExecucaoDosTestes = ExecucaoInicial,
        Verificacoes = [CiAprovada]
    };
}
