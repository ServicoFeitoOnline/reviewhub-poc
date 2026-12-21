using ReviewHub.Validacoes;

namespace ReviewHub.Tests.Validacoes;

public sealed class EnderecoRepositorioTests
{
    [Theory]
    [InlineData("GitLab", "https://gitlab.com/equipe/backend/api.git", null, "equipe/backend/api")]
    [InlineData("GitLab", "https://git.example.org/git/equipe/api/", "https://git.example.org/git", "equipe/api")]
    [InlineData("Bitbucket", "https://bitbucket.org/equipe/api", null, "equipe/api")]
    [InlineData("GitLab", "equipe/api", null, "equipe/api")]
    public void AceitaLinkOuCaminhoDoServidorConfigurado(
        string plataforma, string endereco, string? servidor, string esperado)
    {
        Assert.Equal(esperado, EnderecoRepositorio.ObterCaminho(plataforma, endereco, servidor));
    }

    [Theory]
    [InlineData("https://gitlab.com.example.org/equipe/api")]
    [InlineData("https://gitlab.com:9443/equipe/api")]
    [InlineData("https://usuario@gitlab.com/equipe/api")]
    [InlineData("https://gitlab.com/equipe/api?usuario=teste")]
    [InlineData("https://gitlab.com/equipe/api/-/merge_requests/1")]
    [InlineData("equipe/../api")]
    public void RejeitaEnderecoIncompativelComCadastro(string endereco)
    {
        Assert.Throws<RegraNegocioException>(() => EnderecoRepositorio.ObterCaminho("GitLab", endereco, null));
    }
}
