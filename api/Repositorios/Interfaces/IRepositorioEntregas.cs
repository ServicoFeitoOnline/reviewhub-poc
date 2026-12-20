using System.Data;
using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Repositorios.Interfaces;

public interface IRepositorioEntregas
{
    Task<Entrega?> ObterAsync(long id, CancellationToken token);

    Task<Entrega?> ObterProximaAsync(DateTime agoraUtc, CancellationToken token);

    Task<List<Entrega>> ListarRecentesAsync(string[] projetosIds, int limite, CancellationToken token);

    Task InserirAsync(Entrega entrega, CancellationToken token, IDbTransaction? transacao = null);

    Task AtualizarAsync(Entrega entrega, CancellationToken token, IDbTransaction? transacao = null);

    Task SalvarComRevisaoAsync(RegistroRevisao registro, IReadOnlyList<Entrega> novas, CancellationToken token);

    Task SalvarResultadoAsync(Entrega entrega, ResultadoEntregaDTO resultado, CancellationToken token);
}
