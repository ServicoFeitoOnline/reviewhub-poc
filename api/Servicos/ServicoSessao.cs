using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoSessao(
    IRepositorioContas contas,
    IServicoPermissoes permissoes,
    IPasswordHasher<Conta> verificadorSenha,
    ModoExecucao modo) : IServicoSessao
{
    private Conta? contaAtual;

    public Conta Atual => contaAtual ?? throw new AcessoNegadoException();

    public async Task<bool> CarregarAsync(ClaimsPrincipal usuario, CancellationToken token)
    {
        string? id = usuario.FindFirstValue(ClaimTypes.NameIdentifier);
        string? versao = usuario.FindFirstValue(IServicoSessao.ChaveVersao);
        if (id is null || versao is null) return false;

        Conta? conta = await contas.ObterAsync(id, token);
        if (conta is not { Ativo: true } || conta.Versao.ToString() != versao) return false;

        contaAtual = conta;
        return true;
    }

    public async Task<DadosSessaoDTO> ConsultarAsync(ClaimsPrincipal usuario, CancellationToken token)
    {
        bool autenticado = await CarregarAsync(usuario, token);
        if (!modo.Local) return new DadosSessaoDTO(autenticado, []);

        List<Conta> locais = await contas.ListarLocaisAtivasAsync(token);
        ContaLocalDTO[] perfis = locais.Select(conta => new ContaLocalDTO(conta.Id, conta.Nome, conta.Perfil)).ToArray();
        return new DadosSessaoDTO(autenticado, perfis);
    }

    public async Task<Conta?> AutenticarAsync(CredenciaisDTO credenciais, CancellationToken token)
    {
        if (modo.Local && credenciais.IdLocal is not null)
        {
            Conta? local = await contas.ObterAsync(credenciais.IdLocal, token);
            return local is { Ativo: true, SenhaHash: null } ? local : null;
        }

        if (string.IsNullOrWhiteSpace(credenciais.Email) || string.IsNullOrWhiteSpace(credenciais.Senha))
            return null;

        string email = credenciais.Email.Trim().ToLowerInvariant();
        Conta? conta = await contas.ObterPorEmailAsync(email, token);
        if (conta is not { Ativo: true, SenhaHash: not null }) return null;

        PasswordVerificationResult resultado =
            verificadorSenha.VerifyHashedPassword(conta, conta.SenhaHash, credenciais.Senha);
        return resultado == PasswordVerificationResult.Failed ? null : conta;
    }

    public void ExigirAdministradorGlobal()
    {
        if (!permissoes.EhAdministradorGlobal(Atual)) throw new AcessoNegadoException();
    }

    public Task MarcarNotificacoesComoLidasAsync(DateTimeOffset? ate, CancellationToken token)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        Atual.LeuAte = ate.HasValue && ate.Value < agora ? ate.Value.ToUniversalTime() : agora;
        return contas.RegistrarLeituraAsync(Atual, token);
    }
}
