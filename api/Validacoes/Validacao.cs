using System.Net.Mail;
using System.Text.RegularExpressions;

namespace ReviewHub.Validacoes;

public static partial class Validacao
{
    public const int LimiteTexto = 120;
    public const int LimiteRegra = 1600;
    private const int LimiteEmail = 254;
    private const int MinimoSenha = 12;
    private const int MaximoSenha = 128;

    public static string Obrigatorio(string? valor, string campo, int limite = LimiteTexto)
    {
        string? texto = valor?.Trim();
        if (string.IsNullOrEmpty(texto) || texto.Length > limite)
            throw new RegraNegocioException($"Preencha {campo} com até {limite} caracteres.");

        return texto;
    }

    public static string? Opcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : Obrigatorio(valor, "a identidade externa");

    public static string Email(string? valor)
    {
        string email = Obrigatorio(valor, "o e-mail", LimiteEmail).ToLowerInvariant();
        if (!MailAddress.TryCreate(email, out MailAddress? endereco) || endereco.Address != email)
            throw new RegraNegocioException("Informe um e-mail válido.");

        return email;
    }

    public static string Senha(string? senha)
    {
        if (string.IsNullOrWhiteSpace(senha) || senha.Length is < MinimoSenha or > MaximoSenha)
            throw new RegraNegocioException($"Use de {MinimoSenha} a {MaximoSenha} caracteres na senha.");

        return senha;
    }

    [GeneratedRegex("^[a-z][a-z0-9-]{1,39}$")]
    public static partial Regex IdentificadorProjeto();

    [GeneratedRegex(@"\A[A-Za-z0-9_-][A-Za-z0-9_.-]*(/[A-Za-z0-9_-][A-Za-z0-9_.-]*)+\z")]
    public static partial Regex CaminhoRepositorio();
}
