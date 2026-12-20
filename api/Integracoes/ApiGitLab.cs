using System.Text;
using System.Text.Json;
using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

internal sealed class ApiGitLab(ClienteHttpProvedor http, ConexaoRepositorio conexao)
{
    public async Task<DadosPullRequestDTO> ObterAsync(int idExterno, CancellationToken cancelamento)
    {
        string caminho = $"merge_requests/{idExterno}";
        JsonElement pr = await http.LerJsonAsync(conexao.CriarGet(caminho), cancelamento);
        if (pr.NumeroPositivo("iid") != idExterno || pr.Texto("state") != "opened" ||
            pr.NumeroPositivo("source_project_id") != pr.NumeroPositivo("target_project_id"))
        {
            throw new IntegracaoException("O merge request deve estar aberto e pertencer ao próprio repositório.");
        }

        string sha = IntegracaoGit.ValidarSha(pr.Texto("sha"));
        string diff = await LerDiffAsync(caminho, sha, cancelamento);
        return new DadosPullRequestDTO(idExterno, pr.Texto("title"), pr.Texto("source_branch"),
            pr.Texto("target_branch"), sha, pr.Campo("author").Texto("username"),
            $"{conexao.UrlWeb}/-/merge_requests/{idExterno}", diff);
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

    private async Task<string> LerDiffAsync(string caminho, string sha, CancellationToken cancelamento)
    {
        // A versão imutável impede que um push durante a consulta misture dois commits.
        JsonElement versoes = await http.LerJsonAsync(conexao.CriarGet($"{caminho}/versions?per_page=1"), cancelamento);
        JsonElement maisRecente = versoes.Itens().FirstOrDefault();
        if (maisRecente.ValueKind != JsonValueKind.Object || maisRecente.Texto("head_commit_sha") != sha)
        {
            throw new IntegracaoException("O GitLab ainda não gerou o diff do commit atual.");
        }

        int idVersao = maisRecente.NumeroPositivo("id");
        JsonElement versao = await http.LerJsonAsync(conexao.CriarGet($"{caminho}/versions/{idVersao}"), cancelamento);
        JsonElement arquivos = versao.Campo("diffs");
        if (versao.Texto("head_commit_sha") != sha || versao.Texto("state") != "collected" ||
            !int.TryParse(versao.Texto("real_size"), out int quantidade) ||
            arquivos.ValueKind != JsonValueKind.Array || quantidade != arquivos.GetArrayLength())
        {
            throw new IntegracaoException("O GitLab não entregou a versão completa do diff.");
        }

        StringBuilder alteracoes = new();
        foreach (JsonElement arquivo in arquivos.Itens())
        {
            if (FoiOmitido(arquivo, "too_large") || FoiOmitido(arquivo, "collapsed"))
            {
                throw new IntegracaoException("O GitLab omitiu um arquivo do diff.");
            }

            string caminhoAnterior = arquivo.Texto("old_path");
            string caminhoNovo = arquivo.Texto("new_path");
            if (caminhoAnterior.Any(char.IsControl) || caminhoNovo.Any(char.IsControl))
            {
                throw new IntegracaoException("Há um caminho de arquivo não suportado no diff.");
            }
            alteracoes.Append($"diff --git a/{caminhoAnterior} b/{caminhoNovo}\n");
            alteracoes.Append($"--- a/{caminhoAnterior}\n+++ b/{caminhoNovo}\n");
            alteracoes.Append(arquivo.Texto("diff").TrimEnd('\n')).Append('\n');
        }
        return DiffRevisao.ValidarTamanho(alteracoes.ToString());
    }

    private static bool FoiOmitido(JsonElement arquivo, string chave) =>
        arquivo.TryGetProperty(chave, out JsonElement indicador) && indicador.ValueKind != JsonValueKind.False;
}
