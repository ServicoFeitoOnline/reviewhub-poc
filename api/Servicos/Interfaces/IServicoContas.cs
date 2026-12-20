using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoContas
{
    Task SalvarAsync(string? id, EdicaoContaDTO dados, CancellationToken token);
}
