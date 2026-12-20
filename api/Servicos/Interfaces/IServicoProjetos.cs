using ReviewHub.DTOs;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoProjetos
{
    Task SalvarAsync(EdicaoProjetoDTO dados, CancellationToken token);

    Task SalvarRegraAsync(string id, string codigo, EdicaoRegraDTO dados, CancellationToken token);
}
