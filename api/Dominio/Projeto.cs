namespace ReviewHub.Dominio;

public sealed class Projeto
{
    public required string Id { get; init; }
    public required string Nome { get; set; }
    public required string Tecnologia { get; set; }
    public required string Plataforma { get; init; }
    public required string Repositorio { get; init; }
    public required string Pipeline { get; set; }
    public required string EmailResponsavel { get; set; }
    public bool Local { get; init; }
    public Guid Versao { get; set; } = Guid.NewGuid();
    public List<RegraProjeto> Regras { get; init; } = [];
}

public sealed class RegraProjeto
{
    public required string ProjetoId { get; init; }
    public required string Codigo { get; init; }
    public required string Descricao { get; set; }
    public bool Ativa { get; set; } = true;
}

public sealed record DefinicaoRegra(
    string Codigo, string Titulo, OrigemVerificacao Origem, bool Bloqueante, string Descricao);
