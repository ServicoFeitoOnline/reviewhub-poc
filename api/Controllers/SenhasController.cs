using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ReviewHub.DTOs;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/password")]
[EnableRateLimiting(SessaoController.PoliticaLogin)]
public sealed class SenhasController(IServicoSenhas senhas) : ControllerBase
{
    [HttpPost("forgot")]
    [AllowAnonymous]
    public IActionResult SolicitarRecuperacao()
    {
        return StatusCode(StatusCodes.Status501NotImplemented,
            new { message = "A recuperação de senha por e-mail aguarda implementação." });
    }

    [HttpPost("set")]
    [AllowAnonymous]
    public async Task<IActionResult> DefinirAsync(DefinirSenhaDTO dados, CancellationToken token)
    {
        await senhas.DefinirAsync(dados, token);
        await HttpContext.SignOutAsync();
        return NoContent();
    }

    [HttpPut]
    public async Task<IActionResult> AlterarAsync(AlterarSenhaDTO dados, CancellationToken token)
    {
        await senhas.AlterarAsync(dados, token);
        await HttpContext.SignOutAsync();
        return NoContent();
    }
}
