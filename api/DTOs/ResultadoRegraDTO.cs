using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record ResultadoRegraDTO(
    [property: JsonPropertyName("code")] string Codigo,
    [property: JsonPropertyName("passed")] bool? Passou,
    [property: JsonPropertyName("detail")] string? Detalhe,
    [property: JsonPropertyName("file")] string? Arquivo,
    [property: JsonPropertyName("line")] int? Linha,
    [property: JsonPropertyName("suggestion")] string? Sugestao);
