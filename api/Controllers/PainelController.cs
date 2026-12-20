using Microsoft.AspNetCore.Mvc;
using ReviewHub.DTOs;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/workspace")]
public sealed class PainelController(IServicoPainel painel) : ControllerBase
{
    [HttpGet]
    public Task<DadosPainelDTO> ObterAsync(CancellationToken token) => painel.ObterAsync(token);
}
