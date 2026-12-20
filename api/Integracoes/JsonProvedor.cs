using System.Text.Json;

namespace ReviewHub.Integracoes;

internal static class JsonProvedor
{
    private const string DadosInvalidos = "O provedor retornou dados incompletos ou em formato inesperado.";
    private static readonly JsonSerializerOptions JsonEstrito = new() { AllowDuplicateProperties = false };

    public static JsonElement Ler(byte[] conteudo)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(conteudo, JsonEstrito);
        }
        catch (JsonException)
        {
            throw new IntegracaoException(DadosInvalidos);
        }
    }

    public static JsonElement Campo(this JsonElement item, string nome)
    {
        if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty(nome, out JsonElement campo))
        {
            return campo;
        }
        throw new IntegracaoException(DadosInvalidos);
    }

    public static string Texto(this JsonElement item, string nome)
    {
        JsonElement campo = item.Campo(nome);
        string? valor = campo.ValueKind == JsonValueKind.String ? campo.GetString() : null;
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new IntegracaoException(DadosInvalidos);
        }
        return valor;
    }

    public static int NumeroPositivo(this JsonElement item, string nome)
    {
        JsonElement campo = item.Campo(nome);
        if (campo.ValueKind == JsonValueKind.Number && campo.TryGetInt32(out int numero) && numero > 0)
        {
            return numero;
        }
        throw new IntegracaoException(DadosInvalidos);
    }

    public static JsonElement.ArrayEnumerator Itens(this JsonElement item) =>
        item.ValueKind == JsonValueKind.Array ? item.EnumerateArray() : throw new IntegracaoException(DadosInvalidos);
}
