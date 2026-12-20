namespace ReviewHub.Dominio;

public sealed record RegistroRevisao(Revisao Revisao, int Versao = RegistroRevisao.VersaoInicial)
{
    public const int VersaoInicial = 1;
    public long? ExecucaoAplicada { get; init; }
}
