using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record NovaRevisaoDTO(
    [property: JsonPropertyName("projectId")] string ProjetoId,
    string Branch,
    [property: JsonPropertyName("title")] string Titulo);
