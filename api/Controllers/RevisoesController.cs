using Microsoft.AspNetCore.Mvc;
using ReviewHub.DTOs;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/reviews")]
public sealed class RevisoesController(IServicoRevisoes revisoes) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CriarAsync(NovaRevisaoDTO entrada, CancellationToken token)
    {
        int id = await revisoes.CriarAsync(entrada, token);
        return Ok(new { id });
    }

    [HttpPost("{id:int}/actions")]
    public async Task<IActionResult> DecidirAsync(int id, DecisaoRevisaoDTO entrada, CancellationToken token)
    {
        await revisoes.DecidirAsync(id, entrada, token);
        return NoContent();
    }
}
