using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoPainel
{
    Task<DadosPainelDTO> ObterAsync(CancellationToken token);
}
