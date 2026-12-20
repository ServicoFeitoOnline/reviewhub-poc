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
        if (projeto is null || projeto.Local) throw new NaoEncontradoException();
        AlvoRepositorio alvo = new(projeto);
        if (!git.Configurada(alvo)) throw new NaoEncontradoException();

        int? idExterno = git.LerWebhook(alvo, cabecalhos, corpo);
        if (idExterno is null) return false;

        await entregas.InserirAsync(FabricaEntregas.Sincronizar(projetoId, idExterno.Value), token);
        return true;
    }
}
