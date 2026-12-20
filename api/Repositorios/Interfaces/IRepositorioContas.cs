using System.Data;
using ReviewHub.Dominio;

namespace ReviewHub.Repositorios.Interfaces;

public interface IRepositorioContas
{
    Task<Conta?> ObterAsync(string id, CancellationToken token);

    Task<Conta?> ObterPorEmailAsync(string email, CancellationToken token);

    Task<List<Conta>> ListarLocaisAtivasAsync(CancellationToken token);

    Task<Dictionary<string, Conta>> ListarPorIdAsync(CancellationToken token);

    Task<List<Conta>> BuscarAutoresAsync(string plataforma, string chave, CancellationToken token);

    Task<bool> ExisteOutraComIdentidadeAsync(
        string? id, string email, string? gitLab, string? bitbucket, CancellationToken token);

    Task InserirAsync(Conta conta, CancellationToken token, IDbTransaction? transacao = null);

    Task AtualizarAsync(Conta conta, CancellationToken token);

    Task RegistrarLeituraAsync(Conta conta, CancellationToken token);
}
