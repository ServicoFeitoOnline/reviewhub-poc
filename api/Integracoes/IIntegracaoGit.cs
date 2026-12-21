using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

public interface IIntegracaoGit
{
    bool Configurada(AlvoRepositorio alvo);

    Task TestarConexaoAsync(AlvoRepositorio alvo, CancellationToken cancelamento);

    EventoRepositorioDTO? LerWebhook(AlvoRepositorio alvo, IReadOnlyDictionary<string, string> cabecalhos, byte[] conteudo);

    // Retorna null apenas quando o provedor confirma o encerramento do PR.
    Task<DadosPullRequestDTO?> ObterAsync(
        AlvoRepositorio alvo, int idExterno, CancellationToken cancelamento, bool incluirDiff = true);

    Task PublicarAsync(
        AlvoRepositorio alvo,
        string sha,
        EstadoRevisao estado,
        CancellationToken cancelamento,
        string? branch = null);
}
