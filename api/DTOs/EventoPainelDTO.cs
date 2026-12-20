using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record EventoPainelDTO(
    [property: JsonPropertyName("at")] DateTimeOffset Em,
    [property: JsonPropertyName("actor")] string Autor,
    [property: JsonPropertyName("kind")] TipoEvento Tipo,
    [property: JsonPropertyName("text")] string Texto,
    [property: JsonPropertyName("action")] AcaoRevisao? Acao,
    [property: JsonPropertyName("actorName")] string NomeAutor);
