using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoSincronizacao
{
    Task<ResultadoEntrega> ExecutarAsync(Entrega entrega, Projeto projeto, CancellationToken token);
}
