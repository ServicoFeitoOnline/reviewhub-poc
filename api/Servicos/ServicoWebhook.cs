using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoWebhook(
    IRepositorioProjetos projetos,
    IRepositorioEntregas entregas,
    IIntegracaoGit git,
    IServicoSincronizacao sincronizacao) : IServicoWebhook
{
    public async Task<bool> ReceberAsync(
        string projetoId,
        IReadOnlyDictionary<string, string> cabecalhos,
        byte[] corpo,
        CancellationToken token)
    {
        Projeto? projeto = await projetos.ObterAsync(projetoId, token);
        if (projeto is null || projeto.Local)
        {
            throw new NaoEncontradoException();
        }

        AlvoRepositorio alvo = new(projeto);
        if (!git.Configurada(alvo))
        {
            throw new NaoEncontradoException();
        }

        EventoRepositorioDTO? evento = git.LerWebhook(alvo, cabecalhos, corpo);
        if (evento is null)
        {
            return false;
        }

        Entrega entrega = FabricaEntregas.Sincronizar(projetoId, evento.IdExterno);

        // Registre o encerramento agora, pois o PR pode reabrir antes de a fila consultar o provedor.
        RegistroRevisao? encerrado = null;
        if (evento.Encerrado)
        {
            encerrado = await sincronizacao.PrepararEncerramentoAsync(projetoId, evento, token);
        }

        if (encerrado is null)
        {
            await entregas.InserirAsync(entrega, token);
        }
        else
        {
            await entregas.SalvarComRevisaoAsync(encerrado, [entrega], token);
        }

        return true;
    }
}
