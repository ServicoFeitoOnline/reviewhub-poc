using System.Text;
using System.Text.Json;
using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

internal sealed class ApiGitLab(ClienteHttpProvedor http, ConexaoRepositorio conexao)
{
    public async Task<DadosPullRequestDTO?> ObterAsync(
        int idExterno, CancellationToken cancelamento, bool incluirDiff = true)
    {
        string caminho = $"merge_requests/{idExterno}";
        JsonElement pr = await http.LerJsonAsync(conexao.CriarGet(caminho), cancelamento);
        if (pr.NumeroPositivo("iid") != idExterno)
            throw new IntegracaoException("O GitLab retornou um número de merge request diferente do solicitado.");

        string estado = pr.Texto("state");
        if (estado is "closed" or "merged") return null;
        if (estado != "opened" || pr.NumeroPositivo("source_project_id") != pr.NumeroPositivo("target_project_id"))
        {
            throw new IntegracaoException("O merge request deve estar aberto e pertencer ao próprio repositório.");
        }

        string sha = IntegracaoGit.ValidarSha(pr.Texto("sha")).ToLowerInvariant();
        string diff = string.Empty;
        string? erroDiff = null;
        if (incluirDiff) (diff, erroDiff) = await LerDiffAsync(caminho, sha, cancelamento);
        return new DadosPullRequestDTO(idExterno, pr.Texto("title"), pr.Texto("source_branch"),
            pr.Texto("target_branch"), sha, pr.Campo("author").Texto("username"),
            $"{conexao.UrlWeb}/-/merge_requests/{idExterno}", diff, ErroDiff: erroDiff);
    }

    public Task PublicarAsync(string sha, EstadoRevisao estado, string? branch, CancellationToken cancelamento)
    {
        string situacao = estado switch
        {
            EstadoRevisao.Aprovado => "success",
            EstadoRevisao.Pendente => "pending",
            _ => "failed"
        };
        object corpo = new { name = "ReviewHub", state = situacao, @ref = branch, target_url = conexao.UrlPublica };
        return http.EnviarAsync(conexao.CriarPost($"statuses/{sha}", corpo), cancelamento);
    }

    private async Task<(string Diff, string? Erro)> LerDiffAsync(
        string caminho, string sha, CancellationToken cancelamento)
    {
        // A versão imutável impede que um push durante a consulta misture dois commits.
        JsonElement versoes = await http.LerJsonAsync(conexao.CriarGet($"{caminho}/versions?per_page=1"), cancelamento);
        JsonElement maisRecente = versoes.Itens().FirstOrDefault();
        if (maisRecente.ValueKind != JsonValueKind.Object ||
            !string.Equals(maisRecente.Texto("head_commit_sha"), sha, StringComparison.OrdinalIgnoreCase))
        {
            throw new IntegracaoException("O GitLab ainda não gerou o diff do commit atual.");
        }

        int idVersao = maisRecente.NumeroPositivo("id");
        JsonElement versao = await http.LerJsonAsync(conexao.CriarGet($"{caminho}/versions/{idVersao}"), cancelamento);
        if (!string.Equals(versao.Texto("head_commit_sha"), sha, StringComparison.OrdinalIgnoreCase))
            throw new IntegracaoException("O GitLab retornou um diff de outro commit.");

        if (versao.Texto("state") == "overflow")
            return (string.Empty, "O diff excede os limites do GitLab.");

        JsonElement arquivos = versao.Campo("diffs");
        if (versao.Texto("state") != "collected" ||
            !int.TryParse(versao.Texto("real_size"), out int quantidade) ||
            arquivos.ValueKind != JsonValueKind.Array || quantidade != arquivos.GetArrayLength())
        {
            return (string.Empty, "O GitLab não entregou a versão completa do diff.");
        }

        StringBuilder alteracoes = new();
        foreach (JsonElement arquivo in arquivos.Itens())
        {
            string? trecho = arquivo.TryGetProperty("diff", out JsonElement campo) && campo.ValueKind == JsonValueKind.String
                ? campo.GetString() : null;
            if (FoiOmitido(arquivo, "too_large") || FoiOmitido(arquivo, "collapsed") ||
                string.IsNullOrWhiteSpace(trecho))
            {
                return (string.Empty, "O GitLab não forneceu as alterações de texto de todos os arquivos.");
            }

            string caminhoAnterior = arquivo.Texto("old_path");
            string caminhoNovo = arquivo.Texto("new_path");
            if (caminhoAnterior.Any(char.IsControl) || caminhoNovo.Any(char.IsControl))
            {
                return (string.Empty, "Há um caminho de arquivo não suportado no diff.");
            }
            alteracoes.Append($"diff --git a/{caminhoAnterior} b/{caminhoNovo}\n");
            alteracoes.Append($"--- a/{caminhoAnterior}\n+++ b/{caminhoNovo}\n");
            alteracoes.Append(trecho.TrimEnd('\n')).Append('\n');
        }
        return (alteracoes.ToString(), null);
    }

    private static bool FoiOmitido(JsonElement arquivo, string chave) =>
        arquivo.TryGetProperty(chave, out JsonElement indicador) && indicador.ValueKind != JsonValueKind.False;
}
