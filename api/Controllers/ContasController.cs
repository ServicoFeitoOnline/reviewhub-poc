using Microsoft.AspNetCore.Mvc;
using ReviewHub.DTOs;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/accounts")]
public sealed class ContasController(IServicoContas contas) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CriarAsync(EdicaoContaDTO dados, CancellationToken token)
    {
        await contas.SalvarAsync(null, dados, token);
        return NoContent();
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> AtualizarAsync(string id, EdicaoContaDTO dados, CancellationToken token)
    {
        await contas.SalvarAsync(id, dados, token);
        return NoContent();
    }
}
