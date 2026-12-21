using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record ResultadoConviteDTO(
    [property: JsonPropertyName("sent")] bool Enviado = false,
    [property: JsonPropertyName("localLink")] string? LinkLocal = null,
    [property: JsonPropertyName("message")] string Mensagem = "O envio por e-mail aguarda implementação.");
