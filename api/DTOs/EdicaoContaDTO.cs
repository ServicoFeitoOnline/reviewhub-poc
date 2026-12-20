using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record EdicaoContaDTO(
    [property: JsonPropertyName("name")] string? Nome,
    string? Email,
    [property: JsonPropertyName("role"), JsonRequired] Perfil Perfil,
    [property: JsonPropertyName("active")] bool Ativo,
    [property: JsonPropertyName("allProjects")] bool TodosProjetos,
    [property: JsonPropertyName("projectIds")] string[]? ProjetosIds,
    [property: JsonPropertyName("password")] string? Senha,
    string? GitLab,
    string? Bitbucket,
    [property: JsonPropertyName("stamp")] Guid? Versao);
