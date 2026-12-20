using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/session")]
[AllowAnonymous]
public sealed class SessaoController(IServicoSessao sessao) : ControllerBase
{
    public const string PoliticaLogin = "login";

    [HttpGet]
    public Task<DadosSessaoDTO> ConsultarAsync(CancellationToken token) => sessao.ConsultarAsync(User, token);

    [HttpPost]
    [EnableRateLimiting(PoliticaLogin)]
    public async Task<IActionResult> EntrarAsync(CredenciaisDTO credenciais, CancellationToken token)
    {
        Conta? conta = await sessao.AutenticarAsync(credenciais, token);
        if (conta is null) return Unauthorized();

        ClaimsIdentity identidade = new([
            new Claim(ClaimTypes.NameIdentifier, conta.Id),
            new Claim(IServicoSessao.ChaveVersao, conta.Versao.ToString())
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(new ClaimsPrincipal(identidade));
        return NoContent();
    }

    [HttpDelete]
    public async Task<IActionResult> SairAsync()
    {
        await HttpContext.SignOutAsync();
        return NoContent();
    }
}
