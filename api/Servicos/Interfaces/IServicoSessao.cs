using System.Security.Claims;
using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoSessao
{
    const string ChaveVersao = "stamp";

    Conta Atual { get; }

    Task<bool> CarregarAsync(ClaimsPrincipal usuario, CancellationToken token);

    Task<DadosSessaoDTO> ConsultarAsync(ClaimsPrincipal usuario, CancellationToken token);

    Task<Conta?> AutenticarAsync(CredenciaisDTO credenciais, CancellationToken token);

    void ExigirAdministradorGlobal();

    Task MarcarNotificacoesComoLidasAsync(DateTimeOffset? ate, CancellationToken token);
}
