using Microsoft.Extensions.Configuration;
using NSubstitute;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoProjetosTests
{
    private readonly IRepositorioProjetos projetos = Substitute.For<IRepositorioProjetos>();
    private readonly ServicoProjetos servico;
    private Projeto? projetoInserido;
    private readonly EdicaoProjetoDTO cadastro = new(
        "pedidos", "Pedidos", "GitLab", "", "GitLab CI", "C#", "lider@example.org", null);

    public ServicoProjetosTests()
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

        projetos.InserirAsync(Arg.Do<Projeto>(projeto => projetoInserido = projeto), default)
            .Returns(Task.CompletedTask);
        servico = new ServicoProjetos(sessao, new ServicoPermissoes(), projetos, new ConfigurationBuilder().Build());
    }

    [Fact]
    public async Task PrimeiroVinculoPreservaProjetoENaoAtivaPermissoesDoRobo()
    {
        await servico.SalvarAsync(cadastro, default);
        Projeto projeto = Assert.IsType<Projeto>(projetoInserido);
        Assert.False(projeto.MonitoramentoAtivo);
        projetos.ObterAsync(projeto.Id, default).Returns(projeto);

        EdicaoProjetoDTO vinculo = cadastro with
        {
            Repositorio = "https://gitlab.com/equipe/pedidos.git",
            Versao = projeto.Versao
        };
        await servico.SalvarAsync(vinculo, default);

        await projetos.Received(1).AtualizarAsync(projeto, default);
        Assert.Equal("equipe/pedidos", projeto.Repositorio);
        Assert.True(projeto.MonitoramentoAtivo);
        Assert.False(projeto.ComentarNoGitLab);
        Assert.False(projeto.AprovarNoGitLab);

        EdicaoProjetoDTO outroVinculo = vinculo with { Repositorio = "equipe/outro-repositorio" };
        await Assert.ThrowsAsync<RegraNegocioException>(() => servico.SalvarAsync(outroVinculo, default));
    }

    [Fact]
    public async Task PreferenciasDoRoboSaoExclusivasDeProjetosGitLabVinculados()
    {
        EdicaoProjetoDTO bitbucket = cadastro with
        {
            Plataforma = "Bitbucket",
            Repositorio = "equipe/pedidos",
            AprovarNoGitLab = true
        };

        await Assert.ThrowsAsync<RegraNegocioException>(() => servico.SalvarAsync(bitbucket, default));
        Assert.Null(projetoInserido);
    }
}
