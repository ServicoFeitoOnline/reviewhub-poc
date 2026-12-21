using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

// Os nomes JSON preservam a leitura das revisões já gravadas no PostgreSQL.
public sealed record Revisao(
    int Id,
    [property: JsonPropertyName("ProjectId")] string ProjetoId,
    [property: JsonPropertyName("AuthorId")] string AutorId,
    [property: JsonPropertyName("Title")] string Titulo,
    string Branch,
    [property: JsonPropertyName("Target")] string Destino,
    string Sha,
    [property: JsonPropertyName("Updated")] DateTimeOffset AtualizadoEm,
    [property: JsonPropertyName("Checks")] List<Verificacao> Verificacoes,
    [property: JsonPropertyName("History")] List<EventoRevisao> Historico,
    [property: JsonPropertyName("ExternalId")] int? IdExterno = null,
    string? Url = null)
{
    [JsonPropertyName("Closed")]
    public bool Encerrada { get; init; }

    [JsonPropertyName("LastClosedAt")]
    public DateTimeOffset? UltimoEncerramento { get; init; }

    [JsonPropertyName("InvalidatedRun")]
    public long? ExecucaoInvalidada { get; init; }
}
