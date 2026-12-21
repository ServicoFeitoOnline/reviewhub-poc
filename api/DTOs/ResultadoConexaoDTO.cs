using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record ResultadoConexaoDTO(
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("ok")] bool Sucesso,
    [property: JsonPropertyName("message")] string Mensagem);
