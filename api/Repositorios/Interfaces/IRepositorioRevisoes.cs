using System.Data;
using ReviewHub.Dominio;

namespace ReviewHub.Repositorios.Interfaces;

public interface IRepositorioRevisoes
{
    Task<RegistroRevisao?> ObterAsync(int id, CancellationToken token);

    Task<RegistroRevisao?> ObterPorIdExternoAsync(string projetoId, int idExterno, CancellationToken token);

    Task<List<RegistroRevisao>> ListarAsync(
        string[] projetosDaEquipe,
        string[] projetosDoAutor,
        string autorId,
        CancellationToken token);

    Task<int> ProximoIdAsync(CancellationToken token);

    Task SalvarAsync(RegistroRevisao registro, CancellationToken token, IDbTransaction? transacao = null);
}
