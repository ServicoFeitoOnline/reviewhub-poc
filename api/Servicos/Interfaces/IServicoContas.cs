using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoContas
{
    Task<ResultadoConviteDTO?> SalvarAsync(string? id, EdicaoContaDTO dados, CancellationToken token);
}
