namespace ReviewHub.DTOs;

internal sealed record RevisaoBancoDTO
{
    public required string Conteudo { get; init; }
    public int Versao { get; init; }
    public long? ExecucaoAplicada { get; init; }
}
