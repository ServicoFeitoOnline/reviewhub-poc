using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record DecisaoPipelineDTO(
    [property: JsonPropertyName("state")] EstadoRevisao Estado,
    string Sha,
    [property: JsonPropertyName("run")] long Execucao)
{
    [JsonPropertyName("allowMerge")]
    public bool PodeIntegrar => Estado == EstadoRevisao.Aprovado;
}
