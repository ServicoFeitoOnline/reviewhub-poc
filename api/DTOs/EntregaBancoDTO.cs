namespace ReviewHub.DTOs;

internal sealed record EntregaBancoDTO
{
    public long Id { get; init; }
    public required string Tipo { get; init; }
    public required string ProjetoId { get; init; }
    public int? RevisaoId { get; init; }
    public int? IdExterno { get; init; }
    public string? Sha { get; init; }
    public string? Destinatario { get; init; }
    public string? Mensagem { get; init; }
    public required string Estado { get; init; }
    public int Tentativas { get; init; }
    public string? Erro { get; init; }
    public DateTime CriadaEmUtc { get; init; }
    public DateTime AgendadaParaUtc { get; init; }
    public Guid Versao { get; init; }
}
