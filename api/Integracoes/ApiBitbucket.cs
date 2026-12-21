using System.Text.Json;
using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

internal sealed class ApiBitbucket(ClienteHttpProvedor http, ConexaoRepositorio conexao)
{
    public async Task<DadosPullRequestDTO?> ObterAsync(
        int idExterno, CancellationToken cancelamento, bool incluirDiff = true)
    {
        JsonElement pr = await http.LerJsonAsync(conexao.CriarGet($"pullrequests/{idExterno}"), cancelamento);
        if (pr.NumeroPositivo("id") != idExterno)
            throw new IntegracaoException("O Bitbucket retornou um número de pull request diferente do solicitado.");

        string estado = pr.Texto("state");
        if (estado is "MERGED" or "DECLINED" or "SUPERSEDED") return null;
        JsonElement origem = pr.Campo("source");
        JsonElement destino = pr.Campo("destination");
        if (estado != "OPEN" ||
            origem.Campo("repository").Texto("uuid") != destino.Campo("repository").Texto("uuid"))
        {
            throw new IntegracaoException("O pull request deve estar aberto e pertencer ao próprio repositório.");
        }

        string sha = (await ResolverShaAsync(origem, cancelamento)).ToLowerInvariant();
        string diff = string.Empty;
        string? erroDiff = null;
        if (incluirDiff)
        {
            string shaDestino = await ResolverShaAsync(destino, cancelamento);
            (diff, erroDiff) = await LerDiffAsync(sha, shaDestino, cancelamento);
        }
        return new DadosPullRequestDTO(idExterno, pr.Texto("title"), origem.Campo("branch").Texto("name"),
            destino.Campo("branch").Texto("name"), sha, pr.Campo("author").Texto("uuid"),
            $"{conexao.UrlWeb}/pull-requests/{idExterno}", diff, ErroDiff: erroDiff);
    }

    private async Task<string> ResolverShaAsync(JsonElement branch, CancellationToken cancelamento)
    {
        const int TamanhoHashAbreviado = 12;
        string hash = branch.Campo("commit").Texto("hash");
        if (hash.Length != TamanhoHashAbreviado || !hash.All(char.IsAsciiHexDigit))
        {
            return IntegracaoGit.ValidarSha(hash);
        }

        JsonElement commit = await http.LerJsonAsync(conexao.CriarGet($"commit/{hash}"), cancelamento);
        string shaCompleto = IntegracaoGit.ValidarSha(commit.Texto("hash"));
        if (!shaCompleto.StartsWith(hash, StringComparison.OrdinalIgnoreCase))
        {
            throw new IntegracaoException("O commit do Bitbucket não corresponde ao hash do PR.");
        }
        return shaCompleto;
    }

    public Task PublicarAsync(string sha, EstadoRevisao estado, string? branch, CancellationToken cancelamento)
    {
        string situacao = estado switch
        {
            EstadoRevisao.Aprovado => "SUCCESSFUL",
            EstadoRevisao.Pendente => "INPROGRESS",
            _ => "FAILED"
        };
        object corpo = new
        {
            key = "REVIEWHUB",
            name = "ReviewHub",
            state = situacao,
            refname = branch,
            url = conexao.UrlPublica
        };
        return http.EnviarAsync(conexao.CriarPost($"commit/{sha}/statuses/build", corpo), cancelamento);
    }

    private async Task<(string Diff, string? Erro)> LerDiffAsync(
        string sha, string shaDestino, CancellationToken cancelamento)
    {
        // A API Cloud usa origem antes do destino e topic compara contra a base comum.
        string comparacao = $"{sha}..{shaDestino}?topic=true";
        HttpRequestMessage requisicao = conexao.CriarGet($"diffstat/{comparacao}&pagelen={DiffRevisao.LimiteArquivos}");
        JsonElement estatisticas = await http.LerJsonAsync(requisicao, cancelamento);
        JsonElement arquivos = estatisticas.Campo("values");
        if (arquivos.ValueKind != JsonValueKind.Array ||
            estatisticas.TryGetProperty("next", out JsonElement proximaPagina) &&
            proximaPagina.ValueKind != JsonValueKind.Null)
        {
            return (string.Empty, "A lista de arquivos alterados está incompleta ou excede o limite.");
        }

        HttpRequestMessage requisicaoDiff = conexao.CriarGet($"diff/{comparacao}");
        string diff = await http.LerDiffAsync(requisicaoDiff, cancelamento);
        int arquivosRecebidos = diff.Split('\n')
            .Count(linha => linha.StartsWith("diff --git ", StringComparison.Ordinal));
        if (arquivosRecebidos != arquivos.GetArrayLength())
        {
            return (string.Empty, "O diff do Bitbucket não contém todos os arquivos do PR.");
        }
        return (diff, null);
    }
}
