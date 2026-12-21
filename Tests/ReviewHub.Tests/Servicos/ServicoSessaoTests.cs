using Microsoft.AspNetCore.Identity;
using NSubstitute;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoSessaoTests
{
    [Fact]
    public async Task ConvitePendenteNaoPermiteEntrarPeloAtalhoDasContasLocais()
    {
        Conta convidada = new() { Id = "convidada", Nome = "Ana", Email = "ana@example.org" };
        IRepositorioContas contas = Substitute.For<IRepositorioContas>();
        contas.ObterAsync(convidada.Id, default).Returns(convidada);
        ServicoSessao sessao = new(contas, new ServicoPermissoes(), new PasswordHasher<Conta>(), new ModoExecucao(true));
        CredenciaisDTO credenciais = new(null, null, convidada.Id);

        Assert.Null(await sessao.AutenticarAsync(credenciais, default));
    }
}
