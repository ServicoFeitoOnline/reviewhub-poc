using ReviewHub.Dominio;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoPermissoes : IServicoPermissoes
{
    public bool EhAdministradorGlobal(Conta conta) =>
        conta.Ativo && conta.Perfil == Perfil.Administrador && conta.TodosProjetos;

    public bool TemAcesso(Conta conta, string projetoId) =>
        conta.Ativo && (conta.TodosProjetos || conta.ProjetosIds.Contains(projetoId));

    public bool PodeAdministrar(Conta conta, string projetoId) =>
        conta.Perfil == Perfil.Administrador && TemAcesso(conta, projetoId);

    public bool PodeConsultar(Conta conta, Revisao revisao) =>
        TemAcesso(conta, revisao.ProjetoId) && (conta.Perfil != Perfil.Solicitante || conta.Id == revisao.AutorId);

    public bool PodeSerAutor(Conta conta, string projetoId) =>
        conta.Perfil != Perfil.Gestor && TemAcesso(conta, projetoId);

    public AutorRevisao ObterAutor(Conta conta) =>
        new(conta.Id, conta.Nome, conta.Perfil == Perfil.Administrador);
}
