using Microsoft.AspNetCore.Mvc;
using ReviewHub.DTOs;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Controllers;

[ApiController]
[Route("api/accounts")]
public sealed class ContasController(IServicoContas contas, IServicoSenhas senhas) : ControllerBase
{
    [HttpPost]
    public Task<ResultadoConviteDTO?> CriarAsync(EdicaoContaDTO dados, CancellationToken token)
    {
        return contas.SalvarAsync(null, dados, token);
    }

    [HttpPut("{id}")]
    public Task<ResultadoConviteDTO?> AtualizarAsync(string id, EdicaoContaDTO dados, CancellationToken token)
    {
        return contas.SalvarAsync(id, dados, token);
    }

    [HttpPost("{id}/invite")]
    public Task<ResultadoConviteDTO> ReenviarConviteAsync(string id, CancellationToken token)
    {
        return senhas.ConvidarAsync(id, token);
    }

    [HttpPost("{id}/password-link")]
    public Task<ResultadoConviteDTO> RecuperarLocalmenteAsync(string id, CancellationToken token)
    {
        return senhas.GerarRecuperacaoLocalAsync(id, token);
    }
}
