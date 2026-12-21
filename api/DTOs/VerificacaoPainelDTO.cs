using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record VerificacaoPainelDTO(
    string Id,
    [property: JsonPropertyName("source")] string Origem,
    [property: JsonPropertyName("level")] EstadoRevisao Nivel,
    [property: JsonPropertyName("rule")] string Regra,
    [property: JsonPropertyName("title")] string Titulo,
    [property: JsonPropertyName("detail")] string Detalhe,
    [property: JsonPropertyName("file")] string? Arquivo,
    [property: JsonPropertyName("line")] int? Linha,
    [property: JsonPropertyName("suggestion")] string? Sugestao,
    [property: JsonPropertyName("resolution")] Resolucao? Resolucao,
    [property: JsonPropertyName("reason")] string? Motivo,
    [property: JsonPropertyName("decision")] string? Decisao,
    [property: JsonPropertyName("actions")] IReadOnlyList<AcaoRevisao> Acoes,
    [property: JsonPropertyName("code")] string? Codigo);
