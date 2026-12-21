namespace ReviewHub.Dominio;

public sealed class RelatorioPipeline
{
    public required string ProjetoId { get; init; }
    public required int IdExterno { get; init; }
    public required string Sha { get; init; }
    public string? Destino { get; init; }
    public required List<Verificacao> Verificacoes { get; set; }
    public List<string> TestesRelacionados { get; set; } = [];
    public long ExecucaoDosTestes { get; set; }
    public long Execucao { get; set; }
}
