using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record EdicaoRegraDTO(
    [property: JsonPropertyName("version")] Guid Versao,
    [property: JsonPropertyName("enabled")] bool Ativa,
    [property: JsonPropertyName("description")] string? Descricao);
