using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

public interface IRevisorCodigo
{
    bool Configurado { get; }

    Task TestarConexaoAsync(CancellationToken token);

    Task<List<OcorrenciaRevisaoDTO>> RevisarAsync(
        DadosPullRequestDTO pr,
        IReadOnlyList<InstrucaoRevisaoDTO> regras,
        CancellationToken cancelamento);
}
