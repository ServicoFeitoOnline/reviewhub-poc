using Microsoft.AspNetCore.Mvc;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/deliveries")]
public sealed class EntregasController(IServicoEntregas entregas, IServicoSessao sessao) : ControllerBase
{
    [HttpPost("{id:long}/retry")]
    public async Task<IActionResult> ReagendarAsync(long id, CancellationToken token)
    {
        await entregas.ReagendarAsync(id, sessao.Atual, token);
        return Accepted();
    }
}
