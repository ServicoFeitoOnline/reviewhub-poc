using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoConexoes
{
    Task<IReadOnlyList<ResultadoConexaoDTO>> TestarAsync(string projetoId, CancellationToken token);
}
