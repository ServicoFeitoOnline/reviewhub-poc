using Microsoft.AspNetCore.Mvc;
using ReviewHub.Filtros;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[IntegracaoPendente]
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
