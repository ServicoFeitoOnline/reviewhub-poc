using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

internal static class Webhooks
{
    private const string PrefixoChaveAssinatura = "whsec_";
    private static readonly TimeSpan ToleranciaHorario = TimeSpan.FromMinutes(5);

    public static EventoRepositorioDTO? GitLab(AlvoRepositorio alvo, string segredo,
        IReadOnlyDictionary<string, string> cabecalhos, byte[] conteudo)
    {
        bool valido = segredo.StartsWith(PrefixoChaveAssinatura, StringComparison.Ordinal)
            ? AssinaturaGitLabValida(segredo, cabecalhos, conteudo)
            : ConferirAssinatura(segredo, cabecalhos.GetValueOrDefault("X-Gitlab-Token", ""));
        if (!valido)
        {
            throw new UnauthorizedAccessException();
        }
        if (cabecalhos.GetValueOrDefault("X-Gitlab-Event") != "Merge Request Hook")
        {
            return null;
        }

        JsonElement corpo = JsonProvedor.Ler(conteudo);
        ValidarRepositorio(alvo, corpo.Campo("project").Texto("path_with_namespace"));
        JsonElement pr = corpo.Campo("object_attributes");
        if (corpo.Texto("object_kind") != "merge_request" ||
            pr.Texto("action") is not ("open" or "reopen" or "update" or "close" or "merge") ||
            pr.Texto("state") is not ("opened" or "closed" or "merged"))
        {
            return null;
        }
        bool encerrado = pr.Texto("state") is "closed" or "merged";
        return new EventoRepositorioDTO(pr.NumeroPositivo("iid"), encerrado, LerHorario(pr, "updated_at"));
    }

    public static EventoRepositorioDTO? Bitbucket(AlvoRepositorio alvo, string segredo,
        IReadOnlyDictionary<string, string> cabecalhos, byte[] conteudo)
    {
        byte[] assinatura = HMACSHA256.HashData(Encoding.UTF8.GetBytes(segredo), conteudo);
        string esperada = "sha256=" + Convert.ToHexStringLower(assinatura);
        if (!ConferirAssinatura(esperada, cabecalhos.GetValueOrDefault("X-Hub-Signature", "")))
        {
            throw new UnauthorizedAccessException();
        }
        string evento = cabecalhos.GetValueOrDefault("X-Event-Key", "");
        if (evento is not ("pullrequest:created" or "pullrequest:updated" or "pullrequest:reopened" or
            "pullrequest:fulfilled" or "pullrequest:rejected"))
        {
            return null;
        }

        JsonElement corpo = JsonProvedor.Ler(conteudo);
        ValidarRepositorio(alvo, corpo.Campo("repository").Texto("full_name"));
        JsonElement pr = corpo.Campo("pullrequest");
        string estado = pr.Texto("state");
        if (estado is not ("OPEN" or "MERGED" or "DECLINED" or "SUPERSEDED")) return null;
        return new EventoRepositorioDTO(pr.NumeroPositivo("id"), estado != "OPEN", LerHorario(pr, "updated_on"));
    }

    private static DateTimeOffset? LerHorario(JsonElement pr, string campo)
    {
        if (!pr.TryGetProperty(campo, out JsonElement valor) || valor.ValueKind != JsonValueKind.String) return null;
        string? texto = valor.GetString()?.Replace(" UTC", " +00:00", StringComparison.Ordinal);
        return DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal,
            out DateTimeOffset horario) ? horario : null;
    }

    private static void ValidarRepositorio(AlvoRepositorio alvo, string repositorio)
    {
        if (!string.Equals(alvo.Repositorio, repositorio, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException();
        }
    }

    private static bool AssinaturaGitLabValida(string segredo,
        IReadOnlyDictionary<string, string> cabecalhos, byte[] conteudo)
    {
        string id = cabecalhos.GetValueOrDefault("webhook-id", "");
        string horario = cabecalhos.GetValueOrDefault("webhook-timestamp", "");
        long agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (string.IsNullOrWhiteSpace(id) ||
            !long.TryParse(horario, NumberStyles.None, CultureInfo.InvariantCulture, out long enviadoEm) ||
            enviadoEm < agora - ToleranciaHorario.TotalSeconds || enviadoEm > agora + ToleranciaHorario.TotalSeconds)
        {
            return false;
        }

        byte[] chave;
        try
        {
            chave = Convert.FromBase64String(segredo[PrefixoChaveAssinatura.Length..]);
        }
        catch (FormatException)
        {
            throw new IntegracaoException("A chave de assinatura do GitLab tem formato inválido.");
        }
        if (chave.Length == 0)
        {
            return false;
        }

        using IncrementalHash assinatura = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, chave);
        assinatura.AppendData(Encoding.UTF8.GetBytes($"{id}.{horario}."));
        assinatura.AppendData(conteudo);
        string esperada = "v1," + Convert.ToBase64String(assinatura.GetHashAndReset());
        string[] assinaturasRecebidas = cabecalhos.GetValueOrDefault("webhook-signature", "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return assinaturasRecebidas.Any(assinaturaRecebida => ConferirAssinatura(esperada, assinaturaRecebida));
    }

    private static bool ConferirAssinatura(string esperada, string recebida) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(esperada), Encoding.UTF8.GetBytes(recebida));
}
