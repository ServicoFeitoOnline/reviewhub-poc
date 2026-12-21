using Microsoft.AspNetCore.Identity;
using NSubstitute;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoSenhasTests
{
    private readonly IServicoSessao sessao = Substitute.For<IServicoSessao>();
    private readonly IRepositorioContas contas = Substitute.For<IRepositorioContas>();
    private readonly IRepositorioSenhas senhas = Substitute.For<IRepositorioSenhas>();
    private readonly PasswordHasher<Conta> gerador = new();
    private readonly Conta conta = new() { Id = "ana", Nome = "Ana", Email = "ana@example.org" };

    [Fact]
    public async Task ConviteLocalPermiteDefinirSenhaMasNaoReutilizarOLink()
    {
        ServicoSenhas servico = CriarServico(local: true);
        byte[]? hashGravado = null;
        senhas.RegistrarLinkAsync(conta, Arg.Do<byte[]>(valor => hashGravado = valor), TimeSpan.FromHours(24), default)
            .Returns(true);

        ResultadoConviteDTO convite = await servico.ConvidarAsync(conta.Id, default);
        Assert.NotNull(convite.LinkLocal);
        Assert.StartsWith("/#convite=", convite.LinkLocal);
        Assert.False(convite.Enviado);
        Assert.NotNull(hashGravado);

        string codigo = convite.LinkLocal.Split('=')[1];
        senhas.ObterIdPorLinkAsync(Arg.Is<byte[]>(hash => hash.SequenceEqual(hashGravado)), default)
            .Returns(conta.Id);
        senhas.SalvarSenhaAsync(conta, Arg.Any<string>(), Arg.Is<byte[]>(hash => hash.SequenceEqual(hashGravado)), default)
            .Returns(true, false);

        DefinirSenhaDTO dados = new(codigo, Guid.NewGuid().ToString());
        await servico.DefinirAsync(dados, default);

        // Uma segunda requisição pode ter lido a conta antes da primeira gravação.
        await Assert.ThrowsAsync<RegraNegocioException>(() => servico.DefinirAsync(dados, default));
    }

    [Fact]
    public async Task ForaDoModoLocalConviteFicaPendenteSemGerarLink()
    {
        ServicoSenhas servico = CriarServico(local: false);

        ResultadoConviteDTO convite = await servico.ConvidarAsync(conta.Id, default);

        Assert.False(convite.Enviado);
        Assert.Null(convite.LinkLocal);
        Assert.Contains("aguarda implementação", convite.Mensagem);
        await senhas.DidNotReceiveWithAnyArgs().RegistrarLinkAsync(default!, default!, default, default);
        await Assert.ThrowsAsync<AcessoNegadoException>(() => servico.GerarRecuperacaoLocalAsync(conta.Id, default));
    }

    [Fact]
    public async Task RecuperacaoLocalExigeContaAtivaComPrimeiroAcessoConcluido()
    {
        ServicoSenhas servico = CriarServico(local: true);
        sessao.Atual.Returns(new Conta { Id = "lucas", Nome = "Lucas", Email = "lucas@example.org" });
        await Assert.ThrowsAsync<RegraNegocioException>(() => servico.GerarRecuperacaoLocalAsync(conta.Id, default));

        conta.SenhaHash = gerador.HashPassword(conta, Guid.NewGuid().ToString());
        conta.Ativo = false;
        await Assert.ThrowsAsync<RegraNegocioException>(() => servico.GerarRecuperacaoLocalAsync(conta.Id, default));

        conta.Ativo = true;
        senhas.RegistrarLinkAsync(conta, Arg.Any<byte[]>(), TimeSpan.FromHours(1), default).Returns(true);
        ResultadoConviteDTO recuperacao = await servico.GerarRecuperacaoLocalAsync(conta.Id, default);

        Assert.False(recuperacao.Enviado);
        Assert.NotNull(recuperacao.LinkLocal);
        Assert.StartsWith("/#senha=", recuperacao.LinkLocal);
        await senhas.Received(1).RegistrarLinkAsync(conta, Arg.Any<byte[]>(), TimeSpan.FromHours(1), default);
    }

    [Fact]
    public async Task SenhaAtualIncorretaImpedeAlteracao()
    {
        ServicoSenhas servico = CriarServico(local: false);
        conta.SenhaHash = gerador.HashPassword(conta, Guid.NewGuid().ToString());
        sessao.Atual.Returns(conta);
        AlterarSenhaDTO dados = new(Guid.NewGuid().ToString(), Guid.NewGuid().ToString());

        await Assert.ThrowsAsync<RegraNegocioException>(() => servico.AlterarAsync(dados, default));

        await senhas.DidNotReceiveWithAnyArgs().SalvarSenhaAsync(default!, default!, null, default);
    }

    private ServicoSenhas CriarServico(bool local)
    {
        contas.ObterAsync(conta.Id, default).Returns(conta);
        return new ServicoSenhas(sessao, contas, senhas, gerador, new ModoExecucao(local));
    }
}
