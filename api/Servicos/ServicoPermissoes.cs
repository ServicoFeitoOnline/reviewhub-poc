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
        if (!conta.Ativo)
        {
            return false;
        }

        return conta.TodosProjetos || conta.ProjetosIds.Contains(projetoId);
    }

    public bool PodeAdministrar(Conta conta, string projetoId)
    {
        return conta.Perfil == Perfil.Administrador && TemAcesso(conta, projetoId);
    }

    public bool PodeConsultar(Conta conta, Revisao revisao)
    {
        if (!TemAcesso(conta, revisao.ProjetoId))
        {
            return false;
        }

        if (conta.Perfil == Perfil.Solicitante)
        {
            return conta.Id == revisao.AutorId;
        }

        return true;
    }

    public bool PodeSerAutor(Conta conta, string projetoId)
    {
        return conta.Perfil != Perfil.Gestor && TemAcesso(conta, projetoId);
    }

    public AutorRevisao ObterAutor(Conta conta)
    {
        bool administrador = conta.Perfil == Perfil.Administrador;
        return new AutorRevisao(conta.Id, conta.Nome, administrador);
    }
}
