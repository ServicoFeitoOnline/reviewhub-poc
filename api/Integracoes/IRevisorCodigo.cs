using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

public interface IRevisorCodigo
{
    bool Configurado { get; }

    Task<List<OcorrenciaRevisaoDTO>> RevisarAsync(
        DadosPullRequestDTO pr,
        IReadOnlyList<InstrucaoRevisaoDTO> regras,
        CancellationToken cancelamento);
}
