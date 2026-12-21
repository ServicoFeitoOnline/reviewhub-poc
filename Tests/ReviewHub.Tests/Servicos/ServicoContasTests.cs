using NSubstitute;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoContasTests
{
    [Fact]
    public async Task PerfilDeProjetoNaoSelecionadoImpedeCadastroEConvite()
    {
        IServicoSessao sessao = Substitute.For<IServicoSessao>();
        sessao.Atual.Returns(new Conta
        {
            Id = "admin",
            Nome = "Administrador",
            Email = "admin@example.org",
            Perfil = Perfil.Administrador,
            TodosProjetos = true
        });
        IRepositorioContas contas = Substitute.For<IRepositorioContas>();
        IRepositorioProjetos projetos = Substitute.For<IRepositorioProjetos>();
        projetos.ContarPorIdsAsync(Arg.Any<List<string>>(), default).Returns(1);
        IServicoSenhas senhas = Substitute.For<IServicoSenhas>();
        ServicoContas servico = new(sessao, contas, projetos, senhas, new ModoExecucao(true));
        EdicaoContaDTO dados = new(
            Nome: "Ana",
            Email: "ana@example.org",
            Perfil: Perfil.Solicitante,
            Ativo: true,
            TodosProjetos: false,
            ProjetosIds: ["portal"],
            GitLab: null,
            Bitbucket: null,
            Versao: null,
            PerfilPorProjeto: new() { ["api"] = Perfil.Administrador });

        await Assert.ThrowsAsync<RegraNegocioException>(() => servico.SalvarAsync(null, dados, default));

        await contas.DidNotReceive().InserirAsync(Arg.Any<Conta>(), default);
        await senhas.DidNotReceive().ConvidarAsync(Arg.Any<string>(), default);
    }

    [Fact]
    public async Task SemEnvioDeConviteATrocaDeEmailPreservaOAcessoExistente()
    {
        IServicoSessao sessao = Substitute.For<IServicoSessao>();
        sessao.Atual.Returns(new Conta { Id = "admin", Nome = "Administrador", Email = "admin@example.org" });
        IRepositorioContas contas = Substitute.For<IRepositorioContas>();
        IRepositorioProjetos projetos = Substitute.For<IRepositorioProjetos>();
        IServicoSenhas senhas = Substitute.For<IServicoSenhas>();
        ServicoContas servico = new(sessao, contas, projetos, senhas, new ModoExecucao(false));
        Conta conta = new() { Id = "ana", Nome = "Ana", Email = "ana@example.org", SenhaHash = "hash" };
        contas.ObterAsync(conta.Id, default).Returns(conta);
        EdicaoContaDTO dados = new(
            Nome: conta.Nome,
            Email: "novo@example.org",
            Perfil: Perfil.Solicitante,
            Ativo: true,
            TodosProjetos: true,
            ProjetosIds: null,
            GitLab: null,
            Bitbucket: null,
            Versao: conta.Versao);

        await Assert.ThrowsAsync<RegraNegocioException>(() => servico.SalvarAsync(conta.Id, dados, default));

        Assert.Equal("hash", conta.SenhaHash);
        await contas.DidNotReceive().AtualizarAsync(conta, default);
    }
}
