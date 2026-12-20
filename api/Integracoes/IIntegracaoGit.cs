using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

public interface IIntegracaoGit
{
    bool Configurada(AlvoRepositorio alvo);

    int? LerWebhook(AlvoRepositorio alvo, IReadOnlyDictionary<string, string> cabecalhos, byte[] conteudo);

    Task<DadosPullRequestDTO> ObterAsync(AlvoRepositorio alvo, int idExterno, CancellationToken cancelamento);

    Task PublicarAsync(
        AlvoRepositorio alvo,
        string sha,
        EstadoRevisao estado,
        CancellationToken cancelamento,
        string? branch = null);
}
