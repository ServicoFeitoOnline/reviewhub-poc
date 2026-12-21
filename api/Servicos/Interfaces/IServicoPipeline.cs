using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoPipeline
{
    bool ChaveConfigurada(string projetoId);

    bool ChaveValida(string projetoId, string chave);

    Task<DecisaoPipelineDTO?> ConsultarAsync(
        string projetoId,
        int idExterno,
        string sha,
        long execucao,
        CancellationToken token);

    Task<bool> RegistrarAsync(string projetoId, ExecucaoPipelineDTO entrada, CancellationToken token);
}
