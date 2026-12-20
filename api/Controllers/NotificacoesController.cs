using Microsoft.AspNetCore.Mvc;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/notifications")]
public sealed class NotificacoesController(IServicoSessao sessao) : ControllerBase
{
    [HttpPost("read")]
    public async Task<IActionResult> MarcarComoLidasAsync(CancellationToken token)
    {
        await sessao.MarcarNotificacoesComoLidasAsync(token);
        return NoContent();
    }
}
