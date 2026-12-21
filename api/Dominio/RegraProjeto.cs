namespace ReviewHub.Dominio;

public sealed class RegraProjeto
{
    public required string ProjetoId { get; init; }
    public required string Codigo { get; init; }
    public required string Descricao { get; set; }
    public bool Ativa { get; set; } = true;
}
