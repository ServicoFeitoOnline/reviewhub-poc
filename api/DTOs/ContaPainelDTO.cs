using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record ContaPainelDTO(
    string Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("role")] Perfil Perfil,
    [property: JsonPropertyName("active")] bool Ativo,
    [property: JsonPropertyName("allProjects")] bool TodosProjetos,
    [property: JsonPropertyName("projectIds")] IReadOnlyList<string> ProjetosIds,
    string? Email,
    string? GitLab,
    string? Bitbucket,
    [property: JsonPropertyName("stamp")] Guid? Versao,
    bool Local);
