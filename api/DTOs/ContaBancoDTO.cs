namespace ReviewHub.DTOs;

internal sealed record ContaBancoDTO
{
    public required string Id { get; init; }
    public required string Nome { get; init; }
    public required string Email { get; init; }
    public required string Perfil { get; init; }
    public bool TodosProjetos { get; init; }
    public string[] ProjetosIds { get; init; } = [];
    public required string PerfilPorProjeto { get; init; }
    public bool Ativo { get; init; }
    public bool Local { get; init; }
    public string? SenhaHash { get; init; }
    public string? GitLab { get; init; }
    public string? Bitbucket { get; init; }
    public Guid Versao { get; init; }
    public DateTime? LeuAte { get; init; }
}
