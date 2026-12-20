namespace ReviewHub.Integracoes;

public static class RegistroIntegracoes
{
    private const int LimiteBytesResposta = 2 * 1024 * 1024;
    private static readonly TimeSpan TempoLimiteRequisicao = TimeSpan.FromSeconds(90);

    public static IServiceCollection AdicionarIntegracoes(this IServiceCollection servicos)
    {
        servicos.AddHttpClient<ClienteHttpProvedor>(cliente =>
        {
            cliente.Timeout = TempoLimiteRequisicao;
            cliente.MaxResponseContentBufferSize = LimiteBytesResposta;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        });
        servicos.AddScoped<IIntegracaoGit, IntegracaoGit>();
        servicos.AddScoped<IRevisorCodigo, RevisorOpenAI>();
        return servicos;
    }
}
