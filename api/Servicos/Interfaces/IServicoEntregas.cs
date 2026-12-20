using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoEntregas
{
    Task ReagendarAsync(long id, Conta solicitante, CancellationToken token);

    Task<bool> ProcessarProximaAsync(CancellationToken token);
}
