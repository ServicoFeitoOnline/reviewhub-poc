using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record EntregaPainelDTO(
    long Id,
    [property: JsonPropertyName("kind")] TipoEntrega Tipo,
    [property: JsonPropertyName("state")] EstadoEntrega Estado,
    [property: JsonPropertyName("projectId")] string ProjetoId,
    [property: JsonPropertyName("reviewId")] int? RevisaoId,
    [property: JsonPropertyName("externalId")] int? IdExterno,
    [property: JsonPropertyName("attempts")] int Tentativas,
    [property: JsonPropertyName("error")] string? Erro,
    [property: JsonPropertyName("createdUtc")] DateTime CriadaEmUtc);
