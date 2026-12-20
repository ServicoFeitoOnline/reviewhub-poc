using ReviewHub.Dominio;

namespace ReviewHub.Integracoes;

public sealed class AlvoRepositorio(Projeto projeto)
{
    public string ProjetoId { get; } = projeto.Id;
    public string Plataforma { get; } = projeto.Plataforma;
    public string Repositorio { get; } = projeto.Repositorio;
}
