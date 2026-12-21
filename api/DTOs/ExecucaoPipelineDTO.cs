using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record ExecucaoPipelineDTO(
    [property: JsonPropertyName("externalId")] int IdExterno,
    string Sha,
    [property: JsonPropertyName("run")] long Execucao,
    [property: JsonPropertyName("results")] List<ResultadoRegraDTO> Resultados,
    [property: JsonPropertyName("relatedTests")] List<string>? TestesRelacionados,
    [property: JsonPropertyName("target")] string? Destino = null);
