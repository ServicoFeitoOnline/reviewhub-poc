using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record UsuarioPainelDTO(
    string Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("role")] Perfil Perfil,
    [property: JsonPropertyName("isOwner")] bool AdministradorGlobal,
    [property: JsonPropertyName("readThrough")] DateTimeOffset? LeuAte);
