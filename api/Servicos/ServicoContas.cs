using Microsoft.AspNetCore.Identity;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;
using ReviewHub.Validacoes;

namespace ReviewHub.Servicos;

public sealed class ServicoContas(
    IServicoSessao sessao,
    IRepositorioContas contas,
    IRepositorioProjetos projetos,
    IPasswordHasher<Conta> geradorHash) : IServicoContas
{
    public async Task SalvarAsync(string? id, EdicaoContaDTO dados, CancellationToken token)
    {
        sessao.ExigirAdministradorGlobal();

        if (id == sessao.Atual.Id)
        {
            throw new RegraNegocioException("Outro administrador deve alterar o seu acesso.");
        }

        if (!Enum.IsDefined(dados.Perfil))
        {
            throw new RegraNegocioException("Escolha um perfil válido.");
        }

        string email = Validacao.Email(dados.Email);
        string nome = Validacao.Obrigatorio(dados.Nome, "o nome");
        string? gitLab = Validacao.Opcional(dados.GitLab)?.ToLowerInvariant();
        string? bitbucket = NormalizarBitbucket(dados.Bitbucket);

        if (await contas.ExisteOutraComIdentidadeAsync(id, email, gitLab, bitbucket, token))
        {
            throw new RegraNegocioException("E-mail ou identidade externa já vinculada a outra conta.");
        }

        string[] projetosIds = await ValidarProjetosAsync(dados, token);
        bool informouSenha = !string.IsNullOrEmpty(dados.Senha);
        Conta conta;

        if (id is null)
        {
            conta = new Conta
            {
                Id = Guid.NewGuid().ToString("N"),
                Nome = nome,
                Email = email
            };
        }
        else
        {
            conta = await ObterContaParaEdicaoAsync(id, dados.Versao, informouSenha, token);
            conta.Nome = nome;
            conta.Email = email;
        }

        if (id is null || informouSenha)
        {
            string senha = Validacao.Senha(dados.Senha);
            conta.SenhaHash = geradorHash.HashPassword(conta, senha);
        }

        conta.GitLab = gitLab;
        conta.Bitbucket = bitbucket;
        conta.Perfil = dados.Perfil;
        conta.Ativo = dados.Ativo;
        conta.TodosProjetos = dados.TodosProjetos;
        conta.ProjetosIds = projetosIds;

        if (id is null)
        {
            await contas.InserirAsync(conta, token);
            return;
        }

        await contas.AtualizarAsync(conta, token);
    }

    private async Task<Conta> ObterContaParaEdicaoAsync(
        string id,
        Guid? versao,
        bool informouSenha,
        CancellationToken token)
    {
        Conta conta = await contas.ObterAsync(id, token)
            ?? throw new RegraNegocioException("Conta não encontrada.");

        if (versao != conta.Versao)
        {
            throw new DadosDesatualizadosException();
        }

        if (conta.SenhaHash is null && informouSenha)
        {
            throw new RegraNegocioException("Esta conta usa acesso local.");
        }

        return conta;
    }

    private async Task<string[]> ValidarProjetosAsync(EdicaoContaDTO dados, CancellationToken token)
    {
        if (dados.TodosProjetos)
        {
            return [];
        }

        string[] projetosInformados = dados.ProjetosIds ?? [];
        List<string> idsUnicos = new(projetosInformados.Distinct());

        if (idsUnicos.Count == 0 || await projetos.ContarPorIdsAsync(idsUnicos, token) != idsUnicos.Count)
        {
            throw new RegraNegocioException("Escolha ao menos um projeto válido.");
        }

        return idsUnicos.ToArray();
    }

    private static string? NormalizarBitbucket(string? valor)
    {
        string? identificador = Validacao.Opcional(valor);

        if (identificador is null)
        {
            return null;
        }

        if (!Guid.TryParse(identificador, out Guid uuid))
        {
            throw new RegraNegocioException("UUID do Bitbucket inválido.");
        }

        return uuid.ToString("B");
    }
}
