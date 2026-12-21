using ReviewHub.Integracoes;

namespace ReviewHub.Validacoes;

internal static class EnderecoRepositorio
{
    private const int LimiteUrl = 512;
    private const string BitbucketCloud = "https://bitbucket.org";
    private const string SufixoClone = ".git";

    public static string ObterCaminho(string plataforma, string? entrada, string? servidorGitLab)
    {
        if (plataforma is not ("GitLab" or "Bitbucket"))
        {
            throw new RegraNegocioException("Escolha GitLab ou Bitbucket.");
        }

        if (string.IsNullOrWhiteSpace(entrada))
        {
            return string.Empty;
        }

        string caminho = Validacao.Obrigatorio(entrada, "o endereço do repositório", LimiteUrl);
        if (caminho.Contains("://", StringComparison.Ordinal))
        {
            string servidor = plataforma == "GitLab" ? servidorGitLab ?? IntegracaoGit.UrlPadraoGitLab : BitbucketCloud;
            caminho = ExtrairCaminho(caminho, servidor);
        }

        caminho = caminho.TrimEnd('/');
        if (caminho.EndsWith(SufixoClone, StringComparison.OrdinalIgnoreCase))
        {
            caminho = caminho[..^SufixoClone.Length];
        }

        bool temSubgrupo = caminho.IndexOf('/') != caminho.LastIndexOf('/');
        if (caminho.Length > Validacao.LimiteTexto ||
            !Validacao.CaminhoRepositorio().IsMatch(caminho) ||
            caminho.Contains("/-/", StringComparison.Ordinal) ||
            (plataforma == "Bitbucket" && temSubgrupo))
        {
            throw new RegraNegocioException("Informe a URL HTTPS ou o caminho do repositório, como equipe/projeto.");
        }

        return caminho;
    }

    private static string ExtrairCaminho(string entrada, string servidor)
    {
        // A URL colada nunca substitui o servidor ao qual a credencial está vinculada.
        if (!Uri.TryCreate(servidor.TrimEnd('/') + "/", UriKind.Absolute, out Uri? baseAutorizada) ||
            !Uri.TryCreate(entrada, UriKind.Absolute, out Uri? endereco) ||
            endereco.Scheme != Uri.UriSchemeHttps ||
            endereco.UserInfo.Length > 0 || endereco.Query.Length > 0 || endereco.Fragment.Length > 0 ||
            entrada.Contains('\\') || entrada.Contains('%') || entrada.Contains("/../") || entrada.Contains("/./") ||
            !baseAutorizada.IsBaseOf(endereco))
        {
            throw new RegraNegocioException("Use o endereço HTTPS da instância configurada, sem credenciais, parâmetros ou fragmentos.");
        }

        return baseAutorizada.MakeRelativeUri(endereco).OriginalString;
    }
}
