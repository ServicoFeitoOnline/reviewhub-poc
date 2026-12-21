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
    IServicoSenhas senhas,
    ModoExecucao modo) : IServicoContas
{
    public async Task<ResultadoConviteDTO?> SalvarAsync(string? id, EdicaoContaDTO dados, CancellationToken token)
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
        Dictionary<string, Perfil> perfis = ValidarPerfis(dados, projetosIds);
        bool precisaConvite = id is null;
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
            conta = await ObterContaParaEdicaoAsync(id, dados.Versao, token);
            if (!conta.Local && conta.Email != email)
            {
                if (!modo.Local && conta.SenhaHash is not null)
                {
                    throw new RegraNegocioException(
                        "A alteração do e-mail exige um novo convite. O envio por e-mail aguarda implementação.");
                }

                // O novo endereço precisa ser confirmado antes de liberar o acesso.
                conta.SenhaHash = null;
            }

            precisaConvite = !conta.Local && conta.SenhaHash is null && (!conta.Ativo || conta.Email != email);
            conta.Nome = nome;
            conta.Email = email;
        }

        conta.GitLab = gitLab;
        conta.Bitbucket = bitbucket;
        conta.Perfil = perfis.Count == 0 ? dados.Perfil : perfis[projetosIds[0]];
        conta.Ativo = dados.Ativo;
        conta.TodosProjetos = dados.TodosProjetos;
        conta.ProjetosIds = projetosIds;
        conta.PerfilPorProjeto = perfis;

        if (id is null)
        {
            await contas.InserirAsync(conta, token);
        }
        else
        {
            await contas.AtualizarAsync(conta, token);
        }

        if (precisaConvite && conta.Ativo)
        {
            return await senhas.ConvidarAsync(conta.Id, token);
        }

        return null;
    }

    private async Task<Conta> ObterContaParaEdicaoAsync(
        string id,
        Guid? versao,
        CancellationToken token)
    {
        Conta conta = await contas.ObterAsync(id, token)
            ?? throw new RegraNegocioException("Conta não encontrada.");

        if (versao != conta.Versao)
        {
            throw new DadosDesatualizadosException();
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

    private static Dictionary<string, Perfil> ValidarPerfis(EdicaoContaDTO dados, string[] projetosIds)
    {
        Dictionary<string, Perfil> perfis = dados.PerfilPorProjeto ?? [];
        if (perfis.Count == 0)
        {
            return [];
        }

        if (dados.TodosProjetos || perfis.Count != projetosIds.Length)
        {
            throw new RegraNegocioException("Defina um perfil apenas para cada projeto selecionado.");
        }

        foreach (string projetoId in projetosIds)
        {
            if (!perfis.TryGetValue(projetoId, out Perfil perfil) || !Enum.IsDefined(perfil))
            {
                throw new RegraNegocioException("Escolha um perfil válido para cada projeto selecionado.");
            }
        }

        return perfis;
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
