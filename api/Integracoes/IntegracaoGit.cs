using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

internal sealed class IntegracaoGit(IConfiguration configuracao, ClienteHttpProvedor http) : IIntegracaoGit
{
    private const string GitLab = "GitLab";
    private const string Bitbucket = "Bitbucket";
    internal const string UrlPadraoGitLab = "https://gitlab.com";
    private const int QuantidadeMinimaSegmentos = 2;

    public bool Configurada(AlvoRepositorio alvo) => CriarConexao(alvo) is not null;

    public async Task TestarConexaoAsync(AlvoRepositorio alvo, CancellationToken cancelamento)
    {
        ConexaoRepositorio conexao = ObterConexao(alvo);
        JsonElement repositorio = await http.LerJsonAsync(conexao.CriarGet(string.Empty), cancelamento);
        string campo = alvo.Plataforma == GitLab ? "path_with_namespace" : "full_name";
        if (!string.Equals(repositorio.Texto(campo), alvo.Repositorio, StringComparison.OrdinalIgnoreCase))
            throw new IntegracaoException("O repositório retornado pelo provedor diverge do cadastro.");
    }

    public EventoRepositorioDTO? LerWebhook(
        AlvoRepositorio alvo, IReadOnlyDictionary<string, string> cabecalhos, byte[] conteudo)
    {
        ConexaoRepositorio conexao = ObterConexao(alvo);
        return alvo.Plataforma == GitLab
            ? Webhooks.GitLab(alvo, conexao.SegredoWebhook, cabecalhos, conteudo)
            : Webhooks.Bitbucket(alvo, conexao.SegredoWebhook, cabecalhos, conteudo);
    }

    public Task<DadosPullRequestDTO?> ObterAsync(
        AlvoRepositorio alvo, int idExterno, CancellationToken cancelamento, bool incluirDiff = true)
    {
        if (idExterno <= 0)
        {
            throw new IntegracaoException("Número de pull request inválido.");
        }
        ConexaoRepositorio conexao = ObterConexao(alvo);
        return alvo.Plataforma == GitLab
            ? new ApiGitLab(http, conexao).ObterAsync(idExterno, cancelamento, incluirDiff)
            : new ApiBitbucket(http, conexao).ObterAsync(idExterno, cancelamento, incluirDiff);
    }

    public Task PublicarAsync(
        AlvoRepositorio alvo,
        string sha,
        EstadoRevisao estado,
        CancellationToken cancelamento,
        string? branch = null)
    {
        ConexaoRepositorio conexao = ObterConexao(alvo);
        ValidarSha(sha);
        return alvo.Plataforma == GitLab
            ? new ApiGitLab(http, conexao).PublicarAsync(sha, estado, branch, cancelamento)
            : new ApiBitbucket(http, conexao).PublicarAsync(sha, estado, branch, cancelamento);
    }

    internal static string ValidarSha(string valor)
    {
        const int TamanhoSha1 = 40;
        const int TamanhoSha256 = 64;
        if (valor.Length is not (TamanhoSha1 or TamanhoSha256) || !valor.All(char.IsAsciiHexDigit))
        {
            throw new IntegracaoException("O identificador do commit está incompleto.");
        }
        return valor;
    }

    private ConexaoRepositorio ObterConexao(AlvoRepositorio alvo) =>
        CriarConexao(alvo) ?? throw new IntegracaoException("Configure as credenciais, o webhook e a URL do provedor.");

    private ConexaoRepositorio? CriarConexao(AlvoRepositorio alvo)
    {
        if (string.IsNullOrWhiteSpace(alvo.ProjetoId) || alvo.ProjetoId.Contains(':') ||
            string.IsNullOrWhiteSpace(alvo.Repositorio))
        {
            return null;
        }
        string[] segmentos = alvo.Repositorio.Split('/');
        if (segmentos.Length < QuantidadeMinimaSegmentos || segmentos.Any(segmento =>
            !Regex.IsMatch(segmento, @"\A[A-Za-z0-9_-][A-Za-z0-9_.-]*\z")))
        {
            return null;
        }

        IConfigurationSection projeto = configuracao.GetSection($"Integrations:Projects:{alvo.ProjetoId}");
        string? token = projeto["Token"];
        string? segredo = projeto["WebhookSecret"];
        if (string.IsNullOrWhiteSpace(segredo) || !ClienteHttpProvedor.TokenValido(token))
        {
            return null;
        }

        string? urlPublica = configuracao["Integrations:PublicUrl"];
        if (!UrlHttpsValida(urlPublica))
        {
            urlPublica = null;
        }

        if (alvo.Plataforma == GitLab)
        {
            string servidor = projeto["BaseUrl"] ?? UrlPadraoGitLab;
            if (!UrlHttpsValida(servidor))
            {
                return null;
            }
            string urlBase = servidor.TrimEnd('/');
            string caminho = Uri.EscapeDataString(alvo.Repositorio);
            return new ConexaoRepositorio($"{urlBase}/api/v4/projects/{caminho}", $"{urlBase}/{alvo.Repositorio}",
                urlPublica, segredo, cabecalhos => cabecalhos.Add("PRIVATE-TOKEN", token));
        }

        // O Bitbucket Cloud exige o par workspace/repositório. O GitLab também permite subgrupos.
        if (alvo.Plataforma != Bitbucket || segmentos.Length != QuantidadeMinimaSegmentos ||
            urlPublica is null || !string.IsNullOrWhiteSpace(projeto["BaseUrl"]))
        {
            return null;
        }
        string? email = projeto["ApiEmail"];
        AuthenticationHeaderValue credenciais = string.IsNullOrWhiteSpace(email)
            ? new AuthenticationHeaderValue("Bearer", token)
            : new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{email}:{token}")));
        return new ConexaoRepositorio($"https://api.bitbucket.org/2.0/repositories/{alvo.Repositorio}",
            $"https://bitbucket.org/{alvo.Repositorio}", urlPublica, segredo,
            cabecalhos => cabecalhos.Authorization = credenciais);
    }

    private static bool UrlHttpsValida(string? valor) =>
        Uri.TryCreate(valor, UriKind.Absolute, out Uri? uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 &&
        uri.Query.Length == 0 && uri.Fragment.Length == 0;
}
