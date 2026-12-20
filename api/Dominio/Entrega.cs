using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public enum TipoEntrega
{
    [JsonStringEnumMemberName("sync")] Sincronizacao,
    [JsonStringEnumMemberName("analyze")] Analise,
    [JsonStringEnumMemberName("status")] Status,
    [JsonStringEnumMemberName("email")] Email
}

public enum EstadoEntrega
{
    [JsonStringEnumMemberName("waiting")] Aguardando,
    [JsonStringEnumMemberName("delivered")] Concluida,
    [JsonStringEnumMemberName("failed")] Falhou,
    [JsonStringEnumMemberName("local")] Local,
    [JsonStringEnumMemberName("superseded")] Substituida
}

// Apenas os dados que devem ser gravados depois de concluídas as chamadas externas.
public sealed record ResultadoEntrega(EstadoEntrega Estado, RegistroRevisao? Registro = null)
{
    public IReadOnlyList<Entrega> Proximas { get; init; } = [];
}

public sealed class Entrega
{
    public long Id { get; init; }
    public required TipoEntrega Tipo { get; init; }
    public required string ProjetoId { get; init; }
    public int? RevisaoId { get; init; }
    public int? IdExterno { get; init; }
    public string? Sha { get; init; }
    public string? Destinatario { get; init; }
    public string? Mensagem { get; init; }
    public EstadoEntrega Estado { get; set; }
    public int Tentativas { get; set; }
    public string? Erro { get; set; }
    public DateTime CriadaEmUtc { get; init; } = DateTime.UtcNow;
    public DateTime AgendadaParaUtc { get; set; } = DateTime.UtcNow;
    public Guid Versao { get; set; } = Guid.NewGuid();

    public static Entrega ParaRevisao(Revisao revisao, TipoEntrega tipo) => new()
    {
        Tipo = tipo, ProjetoId = revisao.ProjetoId, RevisaoId = revisao.Id,
        Sha = revisao.Sha, IdExterno = revisao.IdExterno
    };

    public static Entrega Sincronizar(string projetoId, int idExterno) => new()
    {
        Tipo = TipoEntrega.Sincronizacao, ProjetoId = projetoId, IdExterno = idExterno
    };
}
