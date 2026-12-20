using Microsoft.AspNetCore.Mvc;
using ReviewHub.DTOs;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/projects")]
public sealed class ProjetosController(IServicoProjetos projetos) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> SalvarAsync(EdicaoProjetoDTO dados, CancellationToken token)
    {
        await projetos.SalvarAsync(dados, token);
        return NoContent();
    }

    [HttpPut("{id}/rules/{codigo}")]
    public async Task<IActionResult> SalvarRegraAsync(
        string id, string codigo, EdicaoRegraDTO dados, CancellationToken token)
    {
        await projetos.SalvarRegraAsync(id, codigo, dados, token);
        return NoContent();
    }
}
