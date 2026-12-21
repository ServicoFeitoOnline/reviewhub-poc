using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record BranchPainelDTO(
    string Branch,
    [property: JsonPropertyName("title")] string Titulo,
    [property: JsonPropertyName("authorId")] string AutorId,
    [property: JsonPropertyName("authorName")] string NomeAutor,
    [property: JsonPropertyName("projectIds")] IReadOnlyList<string> ProjetosIds);
