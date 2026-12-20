using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ReviewHub.Integrations;

internal static class Webhooks
{
    private const string SigningKeyPrefix = "whsec_";
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(5);

    public static int? GitLab(RepositoryTarget target, string secret, IHeaderDictionary headers, byte[] payload)
    {
        bool valid = secret.StartsWith(SigningKeyPrefix, StringComparison.Ordinal)
            ? HasGitLabSignature(secret, headers, payload)
            : Matches(secret, headers["X-Gitlab-Token"].ToString());
        if (!valid)
        {
            throw new UnauthorizedAccessException();
        }
        if (headers["X-Gitlab-Event"] != "Merge Request Hook")
        {
            return null;
        }

        JsonElement body = ProviderJson.Read(payload);
        RequireRepository(target, body.Field("project").Text("path_with_namespace"));
        JsonElement pull = body.Field("object_attributes");
        if (body.Text("object_kind") != "merge_request" ||
            pull.Text("action") is not ("open" or "reopen" or "update") ||
            pull.Text("state") != "opened")
        {
            return null;
        }
        return pull.PositiveNumber("iid");
    }

    public static int? Bitbucket(RepositoryTarget target, string secret, IHeaderDictionary headers, byte[] payload)
    {
        byte[] digest = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payload);
        string expected = "sha256=" + Convert.ToHexStringLower(digest);
        if (!Matches(expected, headers["X-Hub-Signature"].ToString()))
        {
            throw new UnauthorizedAccessException();
        }
        if (headers["X-Event-Key"].ToString() is not ("pullrequest:created" or "pullrequest:updated"))
        {
            return null;
        }

        JsonElement body = ProviderJson.Read(payload);
        RequireRepository(target, body.Field("repository").Text("full_name"));
        JsonElement pull = body.Field("pullrequest");
        return pull.Text("state") == "OPEN" ? pull.PositiveNumber("id") : null;
    }

    private static void RequireRepository(RepositoryTarget target, string repository)
    {
        if (!string.Equals(target.Repository, repository, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException();
        }
    }

    private static bool HasGitLabSignature(string secret, IHeaderDictionary headers, byte[] payload)
    {
        string id = headers["webhook-id"].ToString();
        string timestamp = headers["webhook-timestamp"].ToString();
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (string.IsNullOrWhiteSpace(id) ||
            !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out long sentAt) ||
            sentAt < now - ClockTolerance.TotalSeconds || sentAt > now + ClockTolerance.TotalSeconds)
        {
            return false;
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(secret[SigningKeyPrefix.Length..]);
        }
        catch (FormatException)
        {
            throw new ProviderException("A chave de assinatura do GitLab tem formato inválido.");
        }
        if (key.Length == 0)
        {
            return false;
        }

        using IncrementalHash signature = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, key);
        signature.AppendData(Encoding.UTF8.GetBytes($"{id}.{timestamp}."));
        signature.AppendData(payload);
        string expected = "v1," + Convert.ToBase64String(signature.GetHashAndReset());
        string[] received = headers["webhook-signature"].ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return received.Any(candidate => Matches(expected, candidate));
    }

    private static bool Matches(string expected, string received) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(received));
}
