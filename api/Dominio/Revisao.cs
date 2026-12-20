using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public sealed record AutorRevisao(string Id, string Nome, bool Administrador);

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
    string? Url = null);
