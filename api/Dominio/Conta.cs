using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public enum Perfil
{
    [JsonStringEnumMemberName("admin")] Administrador,
    [JsonStringEnumMemberName("author")] Solicitante,
    [JsonStringEnumMemberName("manager")] Gestor
}

public sealed class Conta
{
    public required string Id { get; init; }
    public required string Nome { get; set; }
    public required string Email { get; set; }
    public Perfil Perfil { get; set; }
    public bool TodosProjetos { get; set; }
    public string[] ProjetosIds { get; set; } = [];
    public bool Ativo { get; set; } = true;
    public string? SenhaHash { get; set; }
    public string? GitLab { get; set; }
    public string? Bitbucket { get; set; }
    public Guid Versao { get; set; } = Guid.NewGuid();
    public DateTimeOffset? LeuAte { get; set; }

    public bool AdministradorGlobal => Ativo && Perfil == Perfil.Administrador && TodosProjetos;
    public bool TemAcesso(string projetoId) => Ativo && (TodosProjetos || ProjetosIds.Contains(projetoId));
    public bool PodeAdministrar(string projetoId) => Perfil == Perfil.Administrador && TemAcesso(projetoId);
    public bool PodeConsultar(Revisao revisao) =>
        TemAcesso(revisao.ProjetoId) && (Perfil != Perfil.Solicitante || Id == revisao.AutorId);

    public AutorRevisao Autor => new(Id, Nome, Perfil == Perfil.Administrador);
}
