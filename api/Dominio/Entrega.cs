namespace ReviewHub.Dominio;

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
}
