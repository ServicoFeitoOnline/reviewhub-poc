using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record RegraPainelDTO(
    [property: JsonPropertyName("code")] string Codigo,
    [property: JsonPropertyName("title")] string Titulo,
    [property: JsonPropertyName("source")] string Origem,
    [property: JsonPropertyName("blocking")] bool Bloqueante,
    [property: JsonPropertyName("enabled")] bool Ativa,
    [property: JsonPropertyName("description")] string Descricao);
