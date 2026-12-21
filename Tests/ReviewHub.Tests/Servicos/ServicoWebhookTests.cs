using NSubstitute;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoWebhookTests
{
    [Fact]
    public async Task ReaberturaAntesDaSincronizacaoNaoReaproveitaAprovacaoDoMesmoCommit()
    {
        const int idExterno = 42;
        const long execucao = 10;
        Projeto projeto = new()
        {
            Id = "api",
            Nome = "Pedidos",
            Plataforma = "GitLab",
            Repositorio = "equipe/api",
            Tecnologia = "C#",
            Pipeline = "CI",
            EmailResponsavel = "lider@example.org"
        };
        Conta autora = new()
        {
            Id = "ana",
            Nome = "Ana",
            Email = "ana@example.org",
            Perfil = Perfil.Solicitante,
            ProjetosIds = [projeto.Id]
        };
        Verificacao ci = new("ci", OrigemVerificacao.CI, EstadoRevisao.Aprovado, "CI", "Testes concluídos", "");
        Verificacao ia = new("ia", OrigemVerificacao.IA, EstadoRevisao.Aprovado, "IA", "Análise concluída", "");
        Revisao aprovada = new(1, projeto.Id, autora.Id, "Frete", "feature", "main", "abc123",
            DateTimeOffset.UnixEpoch, [ci, ia], [], idExterno);
        RegistroRevisao registro = new(aprovada) { ExecucaoAplicada = execucao };

        IRepositorioProjetos projetos = Substitute.For<IRepositorioProjetos>();
        IRepositorioContas contas = Substitute.For<IRepositorioContas>();
        IRepositorioRevisoes revisoes = Substitute.For<IRepositorioRevisoes>();
        IRepositorioPipelines pipelines = Substitute.For<IRepositorioPipelines>();
        IRepositorioEntregas entregas = Substitute.For<IRepositorioEntregas>();
        IIntegracaoGit git = Substitute.For<IIntegracaoGit>();
        projetos.ObterAsync(projeto.Id, default).Returns(projeto);
        contas.BuscarAutoresAsync(projeto.Plataforma, autora.Id, default).Returns(new List<Conta> { autora });
        revisoes.ObterPorIdExternoAsync(projeto.Id, idExterno, default)
            .Returns(_ => Task.FromResult<RegistroRevisao?>(registro));
        pipelines.ObterAsync(projeto.Id, idExterno, aprovada.Sha, default).Returns(new RelatorioPipeline
        {
            ProjetoId = projeto.Id,
            IdExterno = idExterno,
            Sha = aprovada.Sha,
            Destino = aprovada.Destino,
            Execucao = execucao,
            Verificacoes = [ci]
        });
        Entrega? agendada = null;
        entregas.SalvarComRevisaoAsync(Arg.Any<RegistroRevisao>(), Arg.Any<IReadOnlyList<Entrega>>(), default)
            .Returns(chamada =>
            {
                registro = chamada.Arg<RegistroRevisao>();
                agendada = Assert.Single(chamada.Arg<IReadOnlyList<Entrega>>());
                return Task.CompletedTask;
            });

        Dictionary<string, string> cabecalhos = new();
        byte[] corpo = [];
        git.Configurada(Arg.Any<AlvoRepositorio>()).Returns(true);
        git.LerWebhook(Arg.Any<AlvoRepositorio>(), cabecalhos, corpo)
            .Returns(new EventoRepositorioDTO(idExterno, true, DateTimeOffset.UnixEpoch.AddHours(1)));
        ServicoSincronizacao sincronizacao = new(revisoes, contas, pipelines, new ServicoPermissoes(), git,
            Substitute.For<IRevisorCodigo>());
        ServicoWebhook webhook = new(projetos, entregas, git, sincronizacao);

        await webhook.ReceberAsync(projeto.Id, cabecalhos, corpo, default);
        Assert.True(registro.Revisao.Encerrada);
        Assert.Equal(execucao, registro.Revisao.ExecucaoInvalidada);
        Assert.NotNull(agendada);

        // A primeira consulta ao provedor já encontra o PR aberto de novo.
        git.ObterAsync(Arg.Any<AlvoRepositorio>(), idExterno, default, incluirDiff: false)
            .Returns(new DadosPullRequestDTO(idExterno, aprovada.Titulo, aprovada.Branch, aprovada.Destino,
                aprovada.Sha, autora.Id, "https://git.example.org/equipe/api/42", ""));
        ResultadoEntregaDTO resultado = await sincronizacao.ExecutarAsync(agendada, projeto, default);
        Assert.NotNull(resultado.Registro);
        registro = resultado.Registro;
        Assert.False(registro.Revisao.Encerrada);
        Assert.Null(registro.ExecucaoAplicada);
        Assert.Equal(EstadoRevisao.Pendente, SituacaoRevisao.Calcular(registro.Revisao).Estado);

        await webhook.ReceberAsync(projeto.Id, cabecalhos, corpo, default);
        Assert.False(registro.Revisao.Encerrada);
    }
}
