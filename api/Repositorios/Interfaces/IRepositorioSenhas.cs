using ReviewHub.Dominio;

namespace ReviewHub.Repositorios.Interfaces;

public interface IRepositorioSenhas
{
    Task<bool> RegistrarLinkAsync(Conta conta, byte[] hash, TimeSpan validade, CancellationToken token);

    Task<string?> ObterIdPorLinkAsync(byte[] hash, CancellationToken token);

    Task<bool> SalvarSenhaAsync(Conta conta, string novaSenhaHash, byte[]? hashDoLink, CancellationToken token);
}
