using Microsoft.AspNetCore.Mvc;
using ReviewHub.DTOs;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/notifications")]
public sealed class NotificacoesController(IServicoSessao sessao) : ControllerBase
{
    [HttpPost("read")]
    public async Task<IActionResult> MarcarComoLidasAsync(LeituraNotificacoesDTO leitura, CancellationToken token)
    {
        await sessao.MarcarNotificacoesComoLidasAsync(leitura.Ate, token);
        return NoContent();
    }
}
