using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record ProjetoPainelDTO(
    string Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("platform")] string Plataforma,
    [property: JsonPropertyName("repository")] string Repositorio,
    string Pipeline,
    [property: JsonPropertyName("tech")] string Tecnologia,
    bool Local,
    [property: JsonPropertyName("version")] Guid Versao,
    [property: JsonPropertyName("canAdmin")] bool PodeAdministrar,
    [property: JsonPropertyName("leadEmail")] string? EmailResponsavel,
    [property: JsonPropertyName("connections")] ConexoesPainelDTO? Conexoes,
    [property: JsonPropertyName("rules")] IReadOnlyList<RegraPainelDTO> Regras);
