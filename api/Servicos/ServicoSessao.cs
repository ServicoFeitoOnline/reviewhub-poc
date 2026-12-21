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

    public Conta Atual
    {
        get
        {
            return contaAtual ?? throw new AcessoNegadoException();
        }
    }

    public async Task<bool> CarregarAsync(ClaimsPrincipal usuario, CancellationToken token)
    {
        string? id = usuario.FindFirstValue(ClaimTypes.NameIdentifier);
        string? versao = usuario.FindFirstValue(IServicoSessao.ChaveVersao);

        if (id is null || versao is null)
        {
            return false;
        }

        Conta? conta = await contas.ObterAsync(id, token);

        if (conta is null || !conta.Ativo || conta.Versao.ToString() != versao)
        {
            return false;
        }

        contaAtual = conta;
        return true;
    }

    public async Task<DadosSessaoDTO> ConsultarAsync(ClaimsPrincipal usuario, CancellationToken token)
    {
        bool autenticado = await CarregarAsync(usuario, token);

        if (!modo.Local)
        {
            return new DadosSessaoDTO(autenticado, []);
        }

        List<Conta> contasLocais = await contas.ListarLocaisAtivasAsync(token);
        List<ContaLocalDTO> perfis = [];

        foreach (Conta conta in contasLocais)
        {
            bool perfisDistintos = conta.PerfilPorProjeto.Values.Any(perfil => perfil != conta.Perfil);
            perfis.Add(new ContaLocalDTO(conta.Id, conta.Nome, conta.Perfil, perfisDistintos));
        }

        return new DadosSessaoDTO(autenticado, perfis);
    }

    public async Task<Conta?> AutenticarAsync(CredenciaisDTO credenciais, CancellationToken token)
    {
        if (modo.Local && credenciais.IdLocal is not null)
        {
            Conta? contaLocal = await contas.ObterAsync(credenciais.IdLocal, token);

            if (contaLocal is null || !contaLocal.Local || !contaLocal.Ativo || contaLocal.SenhaHash is not null)
            {
                return null;
            }

            return contaLocal;
        }

        if (string.IsNullOrWhiteSpace(credenciais.Email) || string.IsNullOrWhiteSpace(credenciais.Senha))
        {
            return null;
        }

        string email = credenciais.Email.Trim().ToLowerInvariant();
        Conta? conta = await contas.ObterPorEmailAsync(email, token);

        if (conta is null || !conta.Ativo || conta.SenhaHash is null)
        {
            return null;
        }

        PasswordVerificationResult resultado = verificadorSenha.VerifyHashedPassword(
            conta,
            conta.SenhaHash,
            credenciais.Senha);

        if (resultado == PasswordVerificationResult.Failed)
        {
            return null;
        }

        return conta;
    }

    public void ExigirAdministradorGlobal()
    {
        if (!permissoes.EhAdministradorGlobal(Atual))
        {
            throw new AcessoNegadoException();
        }
    }

    public Task MarcarNotificacoesComoLidasAsync(DateTimeOffset? ate, CancellationToken token)
    {
        DateTimeOffset limiteLeitura = DateTimeOffset.UtcNow;
        if (ate.HasValue && ate.Value < limiteLeitura)
        {
            limiteLeitura = ate.Value.ToUniversalTime();
        }

        Conta conta = Atual;
        conta.LeuAte = limiteLeitura;
        return contas.RegistrarLeituraAsync(conta, token);
    }
}
