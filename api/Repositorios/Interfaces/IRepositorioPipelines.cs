using ReviewHub.Dominio;

namespace ReviewHub.Repositorios.Interfaces;

public interface IRepositorioPipelines
{
    Task<RelatorioPipeline?> ObterAsync(string projetoId, int idExterno, string sha, CancellationToken token);

    Task<bool> RegistrarSeMaisRecenteAsync(RelatorioPipeline relatorio, Entrega sincronizacao, CancellationToken token);
}
