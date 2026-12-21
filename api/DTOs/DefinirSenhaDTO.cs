using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record DefinirSenhaDTO(
    [property: JsonPropertyName("token")] string? Codigo,
    [property: JsonPropertyName("password")] string? Senha);
