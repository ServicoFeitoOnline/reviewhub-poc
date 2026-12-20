using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record CredenciaisDTO(
    string? Email,
    [property: JsonPropertyName("password")] string? Senha,
    [property: JsonPropertyName("localId")] string? IdLocal);
