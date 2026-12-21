using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record ContaLocalDTO(
    string Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("role")] Perfil Perfil,
    [property: JsonPropertyName("mixedRoles")] bool PerfisDistintos);
