using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record ConexoesPainelDTO(
    [property: JsonPropertyName("repository")] bool Repositorio,
    [property: JsonPropertyName("ai")] bool Ia,
    bool Pipeline,
    bool Email);
