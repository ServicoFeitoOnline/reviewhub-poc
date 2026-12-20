using System.Text;
using System.Text.Json;

namespace ReviewHub.Integracoes;

internal sealed class ClienteHttpProvedor(HttpClient cliente)
{
    private static readonly Encoding Utf8Estrito = new UTF8Encoding(false, true);

    internal static bool TokenValido(string? token) =>
        !string.IsNullOrWhiteSpace(token) &&
        token.All(c => char.IsAscii(c) && !char.IsControl(c) && !char.IsWhiteSpace(c));

    public async Task<JsonElement> LerJsonAsync(HttpRequestMessage requisicao, CancellationToken cancelamento)
    {
        byte[] bytes = await EnviarAsync(requisicao, cancelamento);
        return JsonProvedor.Ler(bytes);
    }

    public async Task<string> LerDiffAsync(HttpRequestMessage requisicao, CancellationToken cancelamento)
    {
        byte[] bytes = await EnviarAsync(requisicao, cancelamento);
        try
        {
            return Utf8Estrito.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            throw new IntegracaoException("O diff contém um arquivo fora da codificação UTF-8.");
        }
    }

    public async Task<byte[]> EnviarAsync(HttpRequestMessage requisicao, CancellationToken cancelamento)
    {
        using (requisicao)
        {
            try
            {
                using HttpResponseMessage resposta = await cliente.SendAsync(requisicao, cancelamento);
                if (!resposta.IsSuccessStatusCode)
                {
                    // Corpos de erro externos podem conter trechos de código ou credenciais.
                    throw new IntegracaoException($"O provedor respondeu com HTTP {(int)resposta.StatusCode}.");
                }
                return await resposta.Content.ReadAsByteArrayAsync(cancelamento);
            }
            catch (OperationCanceledException) when (!cancelamento.IsCancellationRequested)
            {
                throw new IntegracaoException("O provedor não respondeu no tempo esperado.");
            }
            catch (HttpRequestException)
            {
                throw new IntegracaoException("Falha de comunicação ou resposta do provedor acima do limite.");
            }
        }
    }
}
