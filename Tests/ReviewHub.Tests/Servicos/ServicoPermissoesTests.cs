using ReviewHub.Dominio;
using ReviewHub.Servicos;

namespace ReviewHub.Tests.Servicos;

public sealed class ServicoPermissoesTests
{
    private readonly ServicoPermissoes permissoes = new();
    private readonly Conta conta = new()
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

    [Fact]
    public void AdministradorDeUmProjetoPodeSerSolicitanteOuGestorEmOutros()
    {
        Revisao outraPessoa = new(42, "portal", "ana", "Desconto", "feat", "main", "abc",
            DateTimeOffset.UnixEpoch, [], []);

        Assert.False(permissoes.EhAdministradorGlobal(conta));
        Assert.True(permissoes.ObterAutor(conta, "api").Administrador);
        Assert.False(permissoes.ObterAutor(conta, "portal").Administrador);
        Assert.False(permissoes.PodeConsultar(conta, outraPessoa));
        Assert.True(permissoes.PodeConsultar(conta, outraPessoa with { AutorId = conta.Id }));
        Assert.True(permissoes.PodeConsultar(conta, outraPessoa with { ProjetoId = "vendas" }));
        Assert.False(permissoes.PodeSerAutor(conta, "vendas"));
    }

    [Fact]
    public void PerfilUnicoAnteriorContinuaRestritoAosProjetosDaConta()
    {
        conta.PerfilPorProjeto.Clear();
        Assert.True(permissoes.PodeAdministrar(conta, "portal"));
        Assert.False(permissoes.TemAcesso(conta, "financeiro"));

        conta.TodosProjetos = true;
        Assert.True(permissoes.EhAdministradorGlobal(conta));
        Assert.True(permissoes.PodeAdministrar(conta, "financeiro"));

        conta.Ativo = false;
        Assert.False(permissoes.EhAdministradorGlobal(conta));
        Assert.False(permissoes.TemAcesso(conta, "portal"));
    }
}
