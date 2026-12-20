using System.Text;
using System.Text.Json;

namespace ReviewHub.Integrations;

internal sealed class ProviderHttp(HttpClient client)
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

    internal static bool IsValidToken(string? token) =>
        !string.IsNullOrWhiteSpace(token) && token.All(c => char.IsAscii(c) && !char.IsControl(c) && !char.IsWhiteSpace(c));

    public async Task<JsonElement> ReadJsonAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        byte[] bytes = await SendAsync(request, cancellationToken);
        return ProviderJson.Read(bytes);
    }

    public async Task<string> ReadDiffAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        byte[] bytes = await SendAsync(request, cancellationToken);
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            throw new ProviderException("O diff contém um arquivo fora da codificação UTF-8.");
        }
    }

    public async Task<byte[]> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using (request)
        {
            try
            {
                using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    // Corpos de erro externos podem conter trechos de código ou credenciais.
                    throw new ProviderException($"O provedor respondeu com HTTP {(int)response.StatusCode}.");
                }
                return await response.Content.ReadAsByteArrayAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ProviderException("O provedor não respondeu no tempo esperado.");
            }
            catch (HttpRequestException)
            {
                throw new ProviderException("Falha de comunicação ou resposta do provedor acima do limite.");
            }
        }
    }
}

internal static class ProviderJson
{
    private const string InvalidData = "O provedor retornou dados incompletos ou em formato inesperado.";
    private static readonly JsonSerializerOptions StrictJson = new() { AllowDuplicateProperties = false };

    public static JsonElement Read(byte[] payload)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(payload, StrictJson);
        }
        catch (JsonException)
        {
            throw new ProviderException(InvalidData);
        }
    }

    public static JsonElement Field(this JsonElement item, string name)
    {
        if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out JsonElement field))
        {
            return field;
        }
        throw new ProviderException(InvalidData);
    }

    public static string Text(this JsonElement item, string name)
    {
        JsonElement field = item.Field(name);
        string? value = field.ValueKind == JsonValueKind.String ? field.GetString() : null;
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ProviderException(InvalidData);
        }
        return value;
    }

    public static int PositiveNumber(this JsonElement item, string name)
    {
        JsonElement field = item.Field(name);
        if (field.ValueKind == JsonValueKind.Number && field.TryGetInt32(out int number) && number > 0)
        {
            return number;
        }
        throw new ProviderException(InvalidData);
    }

    public static JsonElement.ArrayEnumerator Items(this JsonElement item) =>
        item.ValueKind == JsonValueKind.Array ? item.EnumerateArray() : throw new ProviderException(InvalidData);
}
