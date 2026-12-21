using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record AlterarSenhaDTO(
    [property: JsonPropertyName("currentPassword")] string? SenhaAtual,
    [property: JsonPropertyName("password")] string? Senha);
