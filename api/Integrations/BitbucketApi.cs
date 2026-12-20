using System.Text.Json;
using ReviewHub.Domain;

namespace ReviewHub.Integrations;

internal sealed class BitbucketApi(ProviderHttp http, RepositoryConnection repo)
{
    public async Task<PullSnapshot> FetchAsync(int externalId, CancellationToken cancellationToken)
    {
        JsonElement pull = await http.ReadJsonAsync(repo.Get($"pullrequests/{externalId}"), cancellationToken);
        JsonElement source = pull.Field("source");
        JsonElement destination = pull.Field("destination");
        if (pull.PositiveNumber("id") != externalId || pull.Text("state") != "OPEN" ||
            source.Field("repository").Text("uuid") != destination.Field("repository").Text("uuid"))
        {
            throw new ProviderException("O pull request deve estar aberto e pertencer ao próprio repositório.");
        }

        string sha = await ResolveShaAsync(source, cancellationToken);
        string target = await ResolveShaAsync(destination, cancellationToken);
        string diff = await ReadDiffAsync(sha, target, cancellationToken);
        return new PullSnapshot(externalId, pull.Text("title"), source.Field("branch").Text("name"),
            destination.Field("branch").Text("name"), sha, pull.Field("author").Text("uuid"),
            $"{repo.WebUrl}/pull-requests/{externalId}", diff);
    }

    private async Task<string> ResolveShaAsync(JsonElement branch, CancellationToken cancellationToken)
    {
        const int AbbreviatedHashLength = 12;
        string hash = branch.Field("commit").Text("hash");
        if (hash.Length != AbbreviatedHashLength || !hash.All(char.IsAsciiHexDigit))
        {
            return RepositoryGateway.RequireSha(hash);
        }

        JsonElement commit = await http.ReadJsonAsync(repo.Get($"commit/{hash}"), cancellationToken);
        string fullSha = RepositoryGateway.RequireSha(commit.Text("hash"));
        if (!fullSha.StartsWith(hash, StringComparison.OrdinalIgnoreCase))
        {
            throw new ProviderException("O commit do Bitbucket não corresponde ao hash do PR.");
        }
        return fullSha;
    }

    public Task PublishAsync(string sha, ReviewState state, string? branch, CancellationToken cancellationToken)
    {
        string status = state switch
        {
            ReviewState.Approved => "SUCCESSFUL",
            ReviewState.Pending => "INPROGRESS",
            _ => "FAILED"
        };
        object body = new
        {
            key = "REVIEWHUB",
            name = "ReviewHub",
            state = status,
            refname = branch,
            url = repo.PublicUrl
        };
        return http.SendAsync(repo.Post($"commit/{sha}/statuses/build", body), cancellationToken);
    }

    private async Task<string> ReadDiffAsync(string sha, string target, CancellationToken cancellationToken)
    {
        // A API Cloud usa origem antes do destino e topic compara contra a base comum.
        string spec = $"{sha}..{target}?topic=true";
        HttpRequestMessage request = repo.Get($"diffstat/{spec}&pagelen={ReviewPatch.MaximumFiles}");
        JsonElement stats = await http.ReadJsonAsync(request, cancellationToken);
        JsonElement files = stats.Field("values");
        if (files.ValueKind != JsonValueKind.Array ||
            stats.TryGetProperty("next", out JsonElement next) && next.ValueKind != JsonValueKind.Null)
        {
            throw new ProviderException("A lista de arquivos alterados está incompleta ou excede o limite.");
        }

        string diff = ReviewPatch.ValidateSize(await http.ReadDiffAsync(repo.Get($"diff/{spec}"), cancellationToken));
        int received = diff.Split('\n').Count(line => line.StartsWith("diff --git ", StringComparison.Ordinal));
        if (received != files.GetArrayLength())
        {
            throw new ProviderException("O diff do Bitbucket não contém todos os arquivos do PR.");
        }
        return diff;
    }
}
