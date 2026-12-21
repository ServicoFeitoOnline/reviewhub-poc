using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record EdicaoProjetoDTO(
    string? Id,
    [property: JsonPropertyName("name")] string? Nome,
    [property: JsonPropertyName("platform")] string Plataforma,
    [property: JsonPropertyName("repository")] string? Repositorio,
    string? Pipeline,
    [property: JsonPropertyName("tech")] string? Tecnologia,
    [property: JsonPropertyName("leadEmail")] string? EmailResponsavel,
    [property: JsonPropertyName("version")] Guid? Versao,
    [property: JsonPropertyName("monitoring")] bool? MonitoramentoAtivo = null,
    [property: JsonPropertyName("commentOnGitLab")] bool? ComentarNoGitLab = null,
    [property: JsonPropertyName("approveOnGitLab")] bool? AprovarNoGitLab = null);
