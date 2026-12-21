using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;
using ReviewHub.Validacoes;

namespace ReviewHub.Servicos;

public sealed class ServicoSenhas(
    IServicoSessao sessao,
    IRepositorioContas contas,
    IRepositorioSenhas senhas,
    IPasswordHasher<Conta> geradorHash,
    ModoExecucao modo) : IServicoSenhas
{
    private const int TamanhoCodigo = 64;
    private const string LinkInvalido = "O link é inválido ou expirou. Solicite outro link.";
    private static readonly TimeSpan ValidadeConvite = TimeSpan.FromHours(24);
    private static readonly TimeSpan ValidadeRecuperacao = TimeSpan.FromHours(1);

    public async Task<ResultadoConviteDTO> ConvidarAsync(string id, CancellationToken token)
    {
        sessao.ExigirAdministradorGlobal();

        Conta conta = await contas.ObterAsync(id, token) ?? throw new NaoEncontradoException();
        if (conta.Local || !conta.Ativo || conta.SenhaHash is not null)
        {
            throw new RegraNegocioException("Somente contas ativas que aguardam o primeiro acesso podem ser convidadas.");
        }

        if (!modo.Local)
        {
            return new ResultadoConviteDTO();
        }

        return await GerarLinkLocalAsync(conta, convite: true, token);
    }

    public async Task<ResultadoConviteDTO> GerarRecuperacaoLocalAsync(string id, CancellationToken token)
    {
        sessao.ExigirAdministradorGlobal();

        if (!modo.Local)
        {
            throw new AcessoNegadoException();
        }

        Conta conta = await contas.ObterAsync(id, token) ?? throw new NaoEncontradoException();
        if (conta.Local || !conta.Ativo || conta.SenhaHash is null || conta.Id == sessao.Atual.Id)
        {
            throw new RegraNegocioException("Escolha outra conta ativa que já tenha senha.");
        }

        return await GerarLinkLocalAsync(conta, convite: false, token);
    }

    public async Task DefinirAsync(DefinirSenhaDTO dados, CancellationToken token)
    {
        string senha = Validacao.Senha(dados.Senha);
        if (dados.Codigo?.Length != TamanhoCodigo)
        {
            throw new RegraNegocioException(LinkInvalido);
        }

        byte[] hash = CalcularHash(dados.Codigo);
        string id = await senhas.ObterIdPorLinkAsync(hash, token)
            ?? throw new RegraNegocioException(LinkInvalido);

        Conta conta = await contas.ObterAsync(id, token)
            ?? throw new RegraNegocioException(LinkInvalido);

        string novaSenhaHash = geradorHash.HashPassword(conta, senha);
        if (!await senhas.SalvarSenhaAsync(conta, novaSenhaHash, hash, token))
        {
            throw new RegraNegocioException(LinkInvalido);
        }
    }

    public async Task AlterarAsync(AlterarSenhaDTO dados, CancellationToken token)
    {
        Conta conta = sessao.Atual;
        if (conta.Local || conta.SenhaHash is null)
        {
            throw new RegraNegocioException("Esta conta usa acesso local.");
        }

        string atual = Validacao.Senha(dados.SenhaAtual);
        string nova = Validacao.Senha(dados.Senha);
        PasswordVerificationResult resultado = geradorHash.VerifyHashedPassword(conta, conta.SenhaHash, atual);
        if (resultado == PasswordVerificationResult.Failed)
        {
            throw new RegraNegocioException("A senha atual está incorreta.");
        }

        if (atual == nova)
        {
            throw new RegraNegocioException("Escolha uma senha diferente da atual.");
        }

        string novaSenhaHash = geradorHash.HashPassword(conta, nova);
        if (!await senhas.SalvarSenhaAsync(conta, novaSenhaHash, null, token))
        {
            throw new DadosDesatualizadosException();
        }
    }

    private async Task<ResultadoConviteDTO> GerarLinkLocalAsync(Conta conta, bool convite, CancellationToken token)
    {
        TimeSpan validade = convite ? ValidadeConvite : ValidadeRecuperacao;
        string codigo = RandomNumberGenerator.GetHexString(TamanhoCodigo);
        byte[] hash = CalcularHash(codigo);
        if (!await senhas.RegistrarLinkAsync(conta, hash, validade, token))
        {
            throw new DadosDesatualizadosException();
        }

        // O fragmento fica no navegador e não aparece na URL registrada pelo servidor.
        string caminho = convite ? "/#convite=" + codigo : "/#senha=" + codigo;
        return new ResultadoConviteDTO(LinkLocal: caminho);
    }

    private static byte[] CalcularHash(string codigo)
    {
        return SHA256.HashData(Encoding.UTF8.GetBytes(codigo));
    }
}
