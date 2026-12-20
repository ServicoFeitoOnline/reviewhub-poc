using ReviewHub.Domain;

namespace ReviewHub.Integrations;

public sealed record RepositoryTarget(string ProjectId, string Platform, string Repository);

public sealed record PullSnapshot(
    int ExternalId,
    string Title,
    string Branch,
    string Target,
    string Sha,
    string AuthorKey,
    string Url,
    string Diff,
    IReadOnlyList<string>? RelatedTests = null);

public sealed record ReviewInstruction(string Code, string Description, bool Blocking);

public sealed class ProviderException(string message) : Exception(message);

public interface IRepositoryGateway
{
    bool IsConfigured(RepositoryTarget target);

    int? ReadWebhook(RepositoryTarget target, IHeaderDictionary headers, byte[] payload);

    Task<PullSnapshot> FetchAsync(RepositoryTarget target, int externalId, CancellationToken cancellationToken);

    Task PublishAsync(
        RepositoryTarget target,
        string sha,
        ReviewState state,
        CancellationToken cancellationToken,
        string? branch = null);
}

public interface ICodeReviewer
{
    bool IsConfigured { get; }

    Task<List<Finding>> ReviewAsync(
        PullSnapshot pull,
        IReadOnlyList<ReviewInstruction> rules,
        CancellationToken cancellationToken);
}

public static class IntegrationRegistration
{
    private const int ResponseSizeLimit = 2 * 1024 * 1024;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(90);

    public static IServiceCollection AddReviewIntegrations(this IServiceCollection services)
    {
        services.AddHttpClient<ProviderHttp>(client =>
        {
            client.Timeout = RequestTimeout;
            client.MaxResponseContentBufferSize = ResponseSizeLimit;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        });
        services.AddScoped<IRepositoryGateway, RepositoryGateway>();
        services.AddScoped<ICodeReviewer, OpenAiReviewer>();
        return services;
    }
}
