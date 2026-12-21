using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReviewHub.DTOs;
using ReviewHub.Filtros;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

// Esses endpoints recebem eventos dos provedores, sem o cookie de um usuário.
[ApiController]
[IntegracaoPendente]
[AllowAnonymous]
[Route("api/hooks/{id}")]
public sealed class IntegracoesController(IServicoPipeline pipeline, IServicoWebhook webhook) : ControllerBase
{
    private const string CabecalhoChave = "X-ReviewHub-Key";

    [HttpPost("repository")]
    public async Task<IActionResult> ReceberEventoAsync(string id, CancellationToken token)
    {
        using MemoryStream corpo = new();
        await Request.Body.CopyToAsync(corpo, token);
        Dictionary<string, string> cabecalhos = Request.Headers.ToDictionary(
            item => item.Key, item => item.Value.ToString(), StringComparer.OrdinalIgnoreCase);
        bool agendado = await webhook.ReceberAsync(id, cabecalhos, corpo.ToArray(), token);
        return agendado ? Accepted() : NoContent();
    }

    [HttpPost("ci")]
    public async Task<IActionResult> ReceberResultadosAsync(string id, ExecucaoPipelineDTO entrada, CancellationToken token)
    {
        if (!pipeline.ChaveValida(id, Request.Headers[CabecalhoChave].ToString())) return Unauthorized();
        bool registrada = await pipeline.RegistrarAsync(id, entrada, token);
        return registrada ? Accepted() : NoContent();
    }

    [HttpGet("ci/{idExterno:int}/{sha}")]
    public async Task<IActionResult> ConsultarDecisaoAsync(string id, int idExterno, string sha,
        [FromQuery(Name = "run")] long execucao, CancellationToken token)
    {
        if (!pipeline.ChaveValida(id, Request.Headers[CabecalhoChave].ToString())) return Unauthorized();
        DecisaoPipelineDTO? decisao = await pipeline.ConsultarAsync(id, idExterno, sha, execucao, token);
        if (decisao is null) return Conflict(new { allowMerge = false, state = "superseded" });
        return Ok(decisao);
    }
}
