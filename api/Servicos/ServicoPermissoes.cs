using ReviewHub.Dominio;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoPermissoes : IServicoPermissoes
{
    public bool EhAdministradorGlobal(Conta conta)
    {
        return conta.Ativo && conta.Perfil == Perfil.Administrador && conta.TodosProjetos;
    }

    public bool TemAcesso(Conta conta, string projetoId)
    {
        return ObterPerfil(conta, projetoId).HasValue;
    }

    public Perfil? ObterPerfil(Conta conta, string projetoId)
    {
        if (!conta.Ativo)
        {
            return null;
        }

        if (conta.TodosProjetos)
        {
            return conta.Perfil;
        }

        if (!conta.ProjetosIds.Contains(projetoId))
        {
            return null;
        }

        // Contas anteriores aos perfis por projeto têm um único perfil para todos os vínculos.
        if (conta.PerfilPorProjeto.Count == 0)
        {
            return conta.Perfil;
        }

        return conta.PerfilPorProjeto.TryGetValue(projetoId, out Perfil perfil) ? perfil : null;
    }

    public bool PodeAdministrar(Conta conta, string projetoId)
    {
        return ObterPerfil(conta, projetoId) == Perfil.Administrador;
    }

    public bool PodeConsultar(Conta conta, Revisao revisao)
    {
        Perfil? perfil = ObterPerfil(conta, revisao.ProjetoId);
        if (perfil == Perfil.Solicitante)
        {
            return conta.Id == revisao.AutorId;
        }

        return perfil is Perfil.Administrador or Perfil.Gestor;
    }

    public bool PodeSerAutor(Conta conta, string projetoId)
    {
        return ObterPerfil(conta, projetoId) is Perfil.Administrador or Perfil.Solicitante;
    }

    public AutorRevisao ObterAutor(Conta conta, string projetoId)
    {
        bool administrador = PodeAdministrar(conta, projetoId);
        return new AutorRevisao(conta.Id, conta.Nome, administrador);
    }
}
