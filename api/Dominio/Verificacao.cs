using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public sealed record Verificacao(
    string Id,
    [property: JsonPropertyName("Source")] OrigemVerificacao Origem,
    [property: JsonPropertyName("Level")] EstadoRevisao Nivel,
    [property: JsonPropertyName("Rule")] string Regra,
    [property: JsonPropertyName("Title")] string Titulo,
    [property: JsonPropertyName("Detail")] string Detalhe,
    [property: JsonPropertyName("File")] string? Arquivo = null,
    [property: JsonPropertyName("Line")] int? Linha = null,
    [property: JsonPropertyName("Suggestion")] string? Sugestao = null,
    [property: JsonPropertyName("Resolution")] Resolucao? Resolucao = null,
    [property: JsonPropertyName("Reason")] string? Motivo = null,
    [property: JsonPropertyName("Decision")] string? Decisao = null)
{
    internal Verificacao SemDecisao() => this with { Resolucao = null, Motivo = null, Decisao = null };
}
