namespace ReviewHub.Dominio;

public sealed record AlvoRepositorio(string ProjetoId, string Plataforma, string Repositorio);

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
    public AlvoRepositorio Alvo => new(Id, Plataforma, Repositorio);
}

public sealed class RegraProjeto
{
    public required string ProjetoId { get; init; }
    public required string Codigo { get; init; }
    public required string Descricao { get; set; }
    public bool Ativa { get; set; } = true;
    public DefinicaoRegra Definicao => CatalogoRegras.Obter(Codigo);
}

public sealed record DefinicaoRegra(
    string Codigo, string Titulo, OrigemVerificacao Origem, bool Bloqueante, string Descricao);
