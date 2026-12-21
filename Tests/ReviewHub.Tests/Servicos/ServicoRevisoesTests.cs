using NSubstitute;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoRevisoesTests
{
    private const int Id = 7;
    private const string Sha = "abc123";
    private readonly IRepositorioEntregas entregas = Substitute.For<IRepositorioEntregas>();
    private readonly ServicoRevisoes servico;

    public ServicoRevisoesTests()
    {
        IServicoSessao sessao = Substitute.For<IServicoSessao>();
        sessao.Atual.Returns(new Conta
        {
            Id = "ana",
            Nome = "Ana",
            Email = "ana@example.org",
            Perfil = Perfil.Solicitante,
            ProjetosIds = ["api"]
        });

        IRepositorioProjetos projetos = Substitute.For<IRepositorioProjetos>();
        projetos.ObterAsync("api", default).Returns(new Projeto
        {
            Id = "api",
            Nome = "Consultivo",
            Plataforma = "GitLab",
            Repositorio = "equipe/api",
            Tecnologia = "C#",
            Pipeline = "CI",
            EmailResponsavel = "lider@example.org"
        });

        Verificacao aviso = new("aviso", OrigemVerificacao.IA, EstadoRevisao.Aviso,
            CodigosRegra.TesteAusente, "Teste ausente", "");
        Verificacao ci = new("ci", OrigemVerificacao.CI, EstadoRevisao.Aprovado, "CI", "Testes concluídos", "");
        Revisao revisao = new(Id, "api", "ana", "Nova função", "feature", "main", Sha,
            DateTimeOffset.UnixEpoch, [ci, aviso], [], IdExterno: 42);
        IRepositorioRevisoes revisoes = Substitute.For<IRepositorioRevisoes>();
        revisoes.ObterAsync(Id, default).Returns(new RegistroRevisao(revisao));

        servico = new ServicoRevisoes(sessao, new ServicoPermissoes(), Substitute.For<IRepositorioContas>(),
            projetos, revisoes, entregas);
    }

    [Fact]
    public async Task IgnorarAvisoRegistraAprovacaoEEmailSemAgendarEnviosExternos()
    {
        DecisaoRevisaoDTO entrada = new(1, Sha, AcaoRevisao.Ignorar, "aviso", "Teste já existente.");
        await servico.DecidirAsync(Id, entrada, default);

        await entregas.Received(1).SalvarComRevisaoAsync(
            Arg.Is<RegistroRevisao>(registro => registro.Versao == 2 &&
                SituacaoRevisao.Calcular(registro.Revisao).Estado == EstadoRevisao.Aprovado &&
                registro.Revisao.Historico.Any(evento => evento.Texto.Contains("aviso ignorado")) &&
                registro.Revisao.Historico.Any(evento => evento.Texto.Contains("Aguarda implementação"))),
            Arg.Is<IReadOnlyList<Entrega>>(lista => lista.Count == 2 &&
                lista.All(item => item.Estado == EstadoEntrega.Local) &&
                lista.Any(item => item.Tipo == TipoEntrega.Status) &&
                lista.Any(item => item.Tipo == TipoEntrega.Email &&
                    item.Destinatario == "lider@example.org" && item.Mensagem!.Contains("PR #42"))),
            default);
    }

    [Theory]
    [InlineData(2, Sha)]
    [InlineData(1, "anterior")]
    public async Task VersaoOuCommitDivergenteNaoGeraEmail(int versao, string sha)
    {
        DecisaoRevisaoDTO entrada = new(versao, sha, AcaoRevisao.Ignorar, "aviso", null);
        await Assert.ThrowsAsync<DadosDesatualizadosException>(() => servico.DecidirAsync(Id, entrada, default));
        Assert.Empty(entregas.ReceivedCalls());
    }
}
