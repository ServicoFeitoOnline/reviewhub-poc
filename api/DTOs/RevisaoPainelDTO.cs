using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record RevisaoPainelDTO(
    int Id,
    [property: JsonPropertyName("projectId")] string ProjetoId,
    [property: JsonPropertyName("authorId")] string AutorId,
    [property: JsonPropertyName("authorName")] string NomeAutor,
    [property: JsonPropertyName("title")] string Titulo,
    string Branch,
    [property: JsonPropertyName("target")] string Destino,
    string Sha,
    [property: JsonPropertyName("updated")] DateTimeOffset AtualizadoEm,
    [property: JsonPropertyName("externalId")] int? IdExterno,
    string? Url,
    [property: JsonPropertyName("state")] EstadoRevisao Estado,
    [property: JsonPropertyName("ciState")] EstadoRevisao EstadoCi,
    [property: JsonPropertyName("aiState")] EstadoRevisao EstadoIa,
    [property: JsonPropertyName("hasRequest")] bool TemSolicitacao,
    [property: JsonPropertyName("version")] int Versao,
    [property: JsonPropertyName("actions")] IReadOnlyList<AcaoRevisao> Acoes,
    [property: JsonPropertyName("checks")] IReadOnlyList<VerificacaoPainelDTO> Verificacoes,
    [property: JsonPropertyName("history")] IReadOnlyList<EventoPainelDTO> Historico,
    [property: JsonPropertyName("closed")] bool Encerrada);
