using System.Text;
using System.Text.Json;
using ReviewHub.Domain;

namespace ReviewHub.Integrations;

internal sealed class GitLabApi(ProviderHttp http, RepositoryConnection repo)
{
    public async Task<PullSnapshot> FetchAsync(int externalId, CancellationToken cancellationToken)
    {
        string path = $"merge_requests/{externalId}";
        JsonElement pull = await http.ReadJsonAsync(repo.Get(path), cancellationToken);
        if (pull.PositiveNumber("iid") != externalId || pull.Text("state") != "opened" ||
            pull.PositiveNumber("source_project_id") != pull.PositiveNumber("target_project_id"))
        {
            throw new ProviderException("O merge request deve estar aberto e pertencer ao próprio repositório.");
        }

        string sha = RepositoryGateway.RequireSha(pull.Text("sha"));
        string diff = await ReadDiffAsync(path, sha, cancellationToken);
        return new PullSnapshot(externalId, pull.Text("title"), pull.Text("source_branch"),
            pull.Text("target_branch"), sha, pull.Field("author").Text("username"),
            $"{repo.WebUrl}/-/merge_requests/{externalId}", diff);
    }

    public Task PublishAsync(string sha, ReviewState state, string? branch, CancellationToken cancellationToken)
    {
        string status = state switch
        {
            ReviewState.Approved => "success",
            ReviewState.Pending => "pending",
            _ => "failed"
        };
        object body = new { name = "ReviewHub", state = status, @ref = branch, target_url = repo.PublicUrl };
        return http.SendAsync(repo.Post($"statuses/{sha}", body), cancellationToken);
    }

    private async Task<string> ReadDiffAsync(string path, string sha, CancellationToken cancellationToken)
    {
        // A versão imutável impede que um push durante a consulta misture dois commits.
        JsonElement versions = await http.ReadJsonAsync(repo.Get($"{path}/versions?per_page=1"), cancellationToken);
        JsonElement latest = versions.Items().FirstOrDefault();
        if (latest.ValueKind != JsonValueKind.Object || latest.Text("head_commit_sha") != sha)
        {
            throw new ProviderException("O GitLab ainda não gerou o diff do commit atual.");
        }

        int versionId = latest.PositiveNumber("id");
        JsonElement version = await http.ReadJsonAsync(repo.Get($"{path}/versions/{versionId}"), cancellationToken);
        JsonElement files = version.Field("diffs");
        if (version.Text("head_commit_sha") != sha || version.Text("state") != "collected" ||
            !int.TryParse(version.Text("real_size"), out int count) ||
            files.ValueKind != JsonValueKind.Array || count != files.GetArrayLength())
        {
            throw new ProviderException("O GitLab não entregou a versão completa do diff.");
        }

        StringBuilder patch = new();
        foreach (JsonElement file in files.Items())
        {
            if (IsOmitted(file, "too_large") || IsOmitted(file, "collapsed"))
            {
                throw new ProviderException("O GitLab omitiu um arquivo do diff.");
            }

            string oldPath = file.Text("old_path");
            string newPath = file.Text("new_path");
            if (oldPath.Any(char.IsControl) || newPath.Any(char.IsControl))
            {
                throw new ProviderException("Há um caminho de arquivo não suportado no diff.");
            }
            patch.Append($"diff --git a/{oldPath} b/{newPath}\n--- a/{oldPath}\n+++ b/{newPath}\n");
            patch.Append(file.Text("diff").TrimEnd('\n')).Append('\n');
        }
        return ReviewPatch.ValidateSize(patch.ToString());
    }

    private static bool IsOmitted(JsonElement file, string key) =>
        file.TryGetProperty(key, out JsonElement flag) && flag.ValueKind != JsonValueKind.False;
}
