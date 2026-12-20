using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public sealed record EventoRevisao(
    [property: JsonPropertyName("At")] DateTimeOffset Em,
    [property: JsonPropertyName("Actor")] string Autor,
    [property: JsonPropertyName("Text")] string Texto,
    [property: JsonPropertyName("Kind")] TipoEvento Tipo,
    [property: JsonPropertyName("Action")] AcaoRevisao? Acao = null);
