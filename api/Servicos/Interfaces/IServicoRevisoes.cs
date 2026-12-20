using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoRevisoes
{
    Task<int> CriarAsync(NovaRevisaoDTO entrada, CancellationToken token);

    Task DecidirAsync(int id, DecisaoRevisaoDTO entrada, CancellationToken token);
}
