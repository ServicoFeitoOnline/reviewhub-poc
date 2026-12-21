using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoSincronizacao
{
    Task<ResultadoEntregaDTO> ExecutarAsync(Entrega entrega, Projeto projeto, CancellationToken token);

    Task<RegistroRevisao?> PrepararEncerramentoAsync(
        string projetoId,
        EventoRepositorioDTO evento,
        CancellationToken token);
}
