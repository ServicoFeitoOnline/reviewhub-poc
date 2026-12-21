using System.Net.Http.Headers;

namespace ReviewHub.Integracoes;

internal sealed class ConexaoRepositorio(
    string urlApi,
    string urlWeb,
    string? urlPublica,
    string segredoWebhook,
    Action<HttpRequestHeaders> autenticar)
{
    public string UrlWeb { get; } = urlWeb;
    public string? UrlPublica { get; } = urlPublica;
    public string SegredoWebhook { get; } = segredoWebhook;

    public HttpRequestMessage CriarGet(string caminho) =>
        CriarRequisicao(HttpMethod.Get, caminho, null);

    public HttpRequestMessage CriarPost(string caminho, object corpo) =>
        CriarRequisicao(HttpMethod.Post, caminho, JsonContent.Create(corpo));

    private HttpRequestMessage CriarRequisicao(HttpMethod metodo, string caminho, HttpContent? conteudo)
    {
        string url = string.IsNullOrEmpty(caminho) ? urlApi : $"{urlApi}/{caminho}";
        HttpRequestMessage requisicao = new(metodo, url) { Content = conteudo };
        autenticar(requisicao.Headers);
        return requisicao;
    }
}
