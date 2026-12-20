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
    string? Url = null)
{
    [JsonPropertyName("State")]
    public EstadoRevisao Estado => Consolidar([EstadoCi, EstadoIa]);

    [JsonPropertyName("CiState")]
    public EstadoRevisao EstadoCi => EstadoPorOrigem(OrigemVerificacao.CI);

    [JsonPropertyName("AiState")]
    public EstadoRevisao EstadoIa => EstadoPorOrigem(OrigemVerificacao.IA);

    [JsonPropertyName("HasRequest")]
    public bool TemSolicitacao => Verificacoes.Any(item => item.Resolucao == Resolucao.Solicitada);

    private EstadoRevisao EstadoPorOrigem(OrigemVerificacao origem) =>
        Consolidar(Verificacoes.Where(item => item.Origem == origem).Select(EstadoEfetivo));

    private static EstadoRevisao EstadoEfetivo(Verificacao verificacao) =>
        (verificacao.Nivel, verificacao.Resolucao) switch
        {
            (EstadoRevisao.Bloqueado, Resolucao.Aceita) => EstadoRevisao.Aprovado,
            (EstadoRevisao.Aviso, Resolucao.Ignorada) => EstadoRevisao.Aprovado,
            _ => verificacao.Nivel
        };

    // A ausência de resultado de uma das origens nunca libera o PR.
    private static EstadoRevisao Consolidar(IEnumerable<EstadoRevisao> resultados)
    {
        HashSet<EstadoRevisao> estados = resultados.ToHashSet();
        if (estados.Contains(EstadoRevisao.Bloqueado)) return EstadoRevisao.Bloqueado;
        if (estados.Count == 0 || estados.Contains(EstadoRevisao.Pendente)) return EstadoRevisao.Pendente;
        if (estados.Contains(EstadoRevisao.Aviso)) return EstadoRevisao.Aviso;
        return EstadoRevisao.Aprovado;
    }
}
