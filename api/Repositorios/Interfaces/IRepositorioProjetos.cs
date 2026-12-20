using ReviewHub.Dominio;

namespace ReviewHub.Repositorios.Interfaces;

public interface IRepositorioProjetos
{
    Task<Projeto?> ObterAsync(string id, CancellationToken token);

    Task<Projeto?> ObterComRegrasAsync(string id, CancellationToken token);

    Task<List<Projeto>> ListarComRegrasAsync(bool todos, string[] projetosIds, CancellationToken token);

    Task<int> ContarPorIdsAsync(List<string> ids, CancellationToken token);

    Task<bool> ExisteRepositorioAsync(string plataforma, string repositorio, CancellationToken token);

    Task InserirAsync(Projeto projeto, CancellationToken token);

    Task AtualizarAsync(Projeto projeto, CancellationToken token);

    Task AtualizarRegraAsync(Projeto projeto, RegraProjeto regra, CancellationToken token);
}
