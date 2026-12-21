using NSubstitute;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoPainelTests
{
    [Fact]
    public async Task PerfisDistintosRestringemEquipeRevisoesEDecisoesEmCadaProjeto()
    {
        Conta responsavel = new()
        {
            Id = "rafael",
            Nome = "Rafael",
            Email = "rafael@example.org",
            Perfil = Perfil.Administrador,
            ProjetosIds = ["api", "portal", "vendas"],
            PerfilPorProjeto = new()
            {
                ["api"] = Perfil.Administrador,
                ["portal"] = Perfil.Solicitante,
                ["vendas"] = Perfil.Gestor
            }
        };
        Conta autora = new()
        {
            Id = "ana",
            Nome = "Ana",
            Email = "ana@example.org",
            GitLab = "ana-dev",
            Bitbucket = "ana-bb",
            Perfil = Perfil.Solicitante,
            TodosProjetos = true
        };

        IServicoSessao sessao = Substitute.For<IServicoSessao>();
        sessao.Atual.Returns(responsavel);
        IRepositorioContas contas = Substitute.For<IRepositorioContas>();
        contas.ListarPorIdAsync(default).Returns(new Dictionary<string, Conta>
        {
            [autora.Id] = autora,
            [responsavel.Id] = responsavel
        });
        IRepositorioProjetos projetos = Substitute.For<IRepositorioProjetos>();
        projetos.ListarComRegrasAsync(false, responsavel.ProjetosIds, default)
            .Returns(new List<Projeto> { ProjetoLocal("api"), ProjetoLocal("portal"), ProjetoLocal("vendas") });

        IRepositorioRevisoes revisoes = Substitute.For<IRepositorioRevisoes>();
        revisoes.ListarAsync(Arg.Any<string[]>(), Arg.Any<string[]>(), responsavel.Id, default)
            .Returns(new List<RegistroRevisao>
            {
                PedidoDeExcecao(1, "api", autora.Id),
                PedidoDeExcecao(2, "portal", autora.Id),
                PedidoDeExcecao(3, "vendas", autora.Id)
            });
        IRepositorioEntregas entregas = Substitute.For<IRepositorioEntregas>();
        entregas.ListarRecentesAsync(Arg.Any<string[]>(), Arg.Any<int>(), default).Returns(new List<Entrega>());

        ServicoPainel servico = new(sessao, new ServicoPermissoes(), projetos, revisoes, contas, entregas,
            new ModoExecucao(Local: true));
        DadosPainelDTO painel = await servico.ObterAsync(default);

        ContaPainelDTO colega = painel.Contas.Single(conta => conta.Id == autora.Id);
        Assert.DoesNotContain("portal", colega.ProjetosIds);
        Assert.False(colega.TodosProjetos);
        Assert.Null(colega.Email);
        Assert.Equal(autora.GitLab, colega.GitLab);
        Assert.Null(colega.Bitbucket);
        Assert.DoesNotContain(painel.Revisoes, item => item.ProjetoId == "portal");
        RevisaoPainelDTO api = painel.Revisoes.Single(item => item.ProjetoId == "api");
        RevisaoPainelDTO vendas = painel.Revisoes.Single(item => item.ProjetoId == "vendas");
        Assert.Contains(AcaoRevisao.Aceitar, api.Verificacoes.Single().Acoes);
        Assert.Empty(vendas.Verificacoes.Single().Acoes);
        await entregas.Received(1).ListarRecentesAsync(
            Arg.Is<string[]>(ids => ids.Length == 1 && ids[0] == "api"), Arg.Any<int>(), default);
    }

    private static Projeto ProjetoLocal(string id)
    {
        return new Projeto
        {
            Id = id,
            Nome = id,
            Plataforma = id == "api" ? "GitLab" : "Bitbucket",
            Repositorio = "equipe/" + id,
            Pipeline = "GitLab CI",
            Tecnologia = "C#",
            EmailResponsavel = "lider@example.org",
            Local = true
        };
    }

    private static RegistroRevisao PedidoDeExcecao(int id, string projeto, string autor)
    {
        Verificacao bloqueio = new("arq", OrigemVerificacao.IA, EstadoRevisao.Bloqueado,
            CodigosRegra.Arquitetura, "Arquitetura", "Camada incorreta", Resolucao: Resolucao.Solicitada);
        Revisao revisao = new(id, projeto, autor, "Alteração", "feat", "main", "abc",
            DateTimeOffset.UnixEpoch, [bloqueio], []);
        return new RegistroRevisao(revisao);
    }
}
