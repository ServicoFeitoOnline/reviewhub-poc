using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using ReviewHub.Domain;

namespace ReviewHub.Integrations;

internal sealed class RepositoryGateway(IConfiguration configuration, ProviderHttp http) : IRepositoryGateway
{
    private const string GitLab = "GitLab";
    private const string Bitbucket = "Bitbucket";
    private const string DefaultGitLabUrl = "https://gitlab.com";
    private const int WorkspaceAndRepo = 2;

    public bool IsConfigured(RepositoryTarget target) => Connect(target) is not null;

    public int? ReadWebhook(RepositoryTarget target, IHeaderDictionary headers, byte[] payload)
    {
        RepositoryConnection connection = RequireConnection(target);
        return target.Platform == GitLab
            ? Webhooks.GitLab(target, connection.WebhookSecret, headers, payload)
            : Webhooks.Bitbucket(target, connection.WebhookSecret, headers, payload);
    }

    public Task<PullSnapshot> FetchAsync(RepositoryTarget target, int externalId, CancellationToken cancellationToken)
    {
        if (externalId <= 0)
        {
            throw new ProviderException("Número de pull request inválido.");
        }
        RepositoryConnection connection = RequireConnection(target);
        return target.Platform == GitLab
            ? new GitLabApi(http, connection).FetchAsync(externalId, cancellationToken)
            : new BitbucketApi(http, connection).FetchAsync(externalId, cancellationToken);
    }

    public Task PublishAsync(
        RepositoryTarget target,
        string sha,
        ReviewState state,
        CancellationToken cancellationToken,
        string? branch = null)
    {
        RepositoryConnection connection = RequireConnection(target);
        RequireSha(sha);
        return target.Platform == GitLab
            ? new GitLabApi(http, connection).PublishAsync(sha, state, branch, cancellationToken)
            : new BitbucketApi(http, connection).PublishAsync(sha, state, branch, cancellationToken);
    }

    internal static string RequireSha(string value)
    {
        const int Sha1Length = 40;
        const int Sha256Length = 64;
        if (value.Length is not (Sha1Length or Sha256Length) || !value.All(char.IsAsciiHexDigit))
        {
            throw new ProviderException("O identificador do commit está incompleto.");
        }
        return value;
    }

    private RepositoryConnection RequireConnection(RepositoryTarget target) =>
        Connect(target) ?? throw new ProviderException("Configure as credenciais, o webhook e a URL do provedor.");

    private RepositoryConnection? Connect(RepositoryTarget target)
    {
        if (string.IsNullOrWhiteSpace(target.ProjectId) || target.ProjectId.Contains(':') ||
            string.IsNullOrWhiteSpace(target.Repository))
        {
            return null;
        }
        string[] segments = target.Repository.Split('/');
        if (segments.Length < WorkspaceAndRepo || segments.Any(segment =>
            !Regex.IsMatch(segment, @"\A[A-Za-z0-9_-][A-Za-z0-9_.-]*\z")))
        {
            return null;
        }

        IConfigurationSection project = configuration.GetSection($"Integrations:Projects:{target.ProjectId}");
        string? token = project["Token"];
        string? secret = project["WebhookSecret"];
        if (string.IsNullOrWhiteSpace(secret) || !ProviderHttp.IsValidToken(token))
        {
            return null;
        }

        string? publicUrl = configuration["Integrations:PublicUrl"];
        if (!IsHttpsUrl(publicUrl))
        {
            publicUrl = null;
        }

        if (target.Platform == GitLab)
        {
            string host = project["BaseUrl"] ?? DefaultGitLabUrl;
            if (!IsHttpsUrl(host))
            {
                return null;
            }
            string baseUrl = host.TrimEnd('/');
            string path = Uri.EscapeDataString(target.Repository);
            return new RepositoryConnection($"{baseUrl}/api/v4/projects/{path}", $"{baseUrl}/{target.Repository}",
                publicUrl, secret, headers => headers.Add("PRIVATE-TOKEN", token));
        }

        if (target.Platform != Bitbucket || segments.Length != WorkspaceAndRepo ||
            publicUrl is null || !string.IsNullOrWhiteSpace(project["BaseUrl"]))
        {
            return null;
        }
        string? email = project["ApiEmail"];
        AuthenticationHeaderValue credentials = string.IsNullOrWhiteSpace(email)
            ? new AuthenticationHeaderValue("Bearer", token)
            : new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{email}:{token}")));
        return new RepositoryConnection($"https://api.bitbucket.org/2.0/repositories/{target.Repository}",
            $"https://bitbucket.org/{target.Repository}", publicUrl, secret, headers => headers.Authorization = credentials);
    }

    private static bool IsHttpsUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 &&
        uri.Query.Length == 0 && uri.Fragment.Length == 0;
}

internal sealed class RepositoryConnection(
    string apiUrl,
    string webUrl,
    string? publicUrl,
    string webhookSecret,
    Action<HttpRequestHeaders> authenticate)
{
    public string WebUrl { get; } = webUrl;
    public string? PublicUrl { get; } = publicUrl;
    public string WebhookSecret { get; } = webhookSecret;

    public HttpRequestMessage Get(string path) => Request(HttpMethod.Get, path, null);

    public HttpRequestMessage Post(string path, object body) => Request(HttpMethod.Post, path, JsonContent.Create(body));

    private HttpRequestMessage Request(HttpMethod method, string path, HttpContent? content)
    {
        HttpRequestMessage request = new(method, $"{apiUrl}/{path}") { Content = content };
        authenticate(request.Headers);
        return request;
    }
}
