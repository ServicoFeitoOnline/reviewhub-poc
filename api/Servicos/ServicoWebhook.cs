using ReviewHub.Dominio;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoWebhook(IRepositorioProjetos projetos, IRepositorioEntregas entregas, IIntegracaoGit git) : IServicoWebhook
{
    public async Task<bool> ReceberAsync(string projetoId, IReadOnlyDictionary<string, string> cabecalhos,
        byte[] corpo, CancellationToken token)
    {
        Projeto? projeto = await projetos.ObterAsync(projetoId, token);
        if (projeto is null || projeto.Local || !git.Configurada(projeto.Alvo)) throw new NaoEncontradoException();

        int? idExterno = git.LerWebhook(projeto.Alvo, cabecalhos, corpo);
        if (idExterno is null) return false;

        await entregas.InserirAsync(Entrega.Sincronizar(projetoId, idExterno.Value), token);
        return true;
    }
}
