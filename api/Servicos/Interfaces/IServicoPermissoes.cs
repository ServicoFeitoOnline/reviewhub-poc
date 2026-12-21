using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoPermissoes
{
    bool EhAdministradorGlobal(Conta conta);

    bool TemAcesso(Conta conta, string projetoId);

    Perfil? ObterPerfil(Conta conta, string projetoId);

    bool PodeAdministrar(Conta conta, string projetoId);

    bool PodeConsultar(Conta conta, Revisao revisao);

    bool PodeSerAutor(Conta conta, string projetoId);

    AutorRevisao ObterAutor(Conta conta, string projetoId);
}
