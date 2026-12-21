namespace ReviewHub.Dominio;

public sealed class Projeto
{
    public required string Id { get; init; }
    public required string Nome { get; set; }
    public required string Tecnologia { get; set; }
    public required string Plataforma { get; set; }
    public required string Repositorio { get; set; }
    public required string Pipeline { get; set; }
    public required string EmailResponsavel { get; set; }
    public bool Local { get; init; }
    public bool MonitoramentoAtivo { get; set; } = true;
    public bool ComentarNoGitLab { get; set; }
    public bool AprovarNoGitLab { get; set; }
    public Guid Versao { get; set; } = Guid.NewGuid();
    public List<RegraProjeto> Regras { get; init; } = [];
}
