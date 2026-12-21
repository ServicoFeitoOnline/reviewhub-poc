namespace ReviewHub.DTOs;

internal sealed record RelatorioPipelineBancoDTO
{
    public string? Destino { get; init; }
    public required string Verificacoes { get; init; }
    public string[] TestesRelacionados { get; init; } = [];
    public long Execucao { get; init; }
    public long ExecucaoDosTestes { get; init; }
}
