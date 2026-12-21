namespace ReviewHub.Servicos.Interfaces;

public interface IServicoWebhook
{
    Task<bool> ReceberAsync(
        string projetoId,
        IReadOnlyDictionary<string, string> cabecalhos,
        byte[] corpo,
        CancellationToken token);
}
