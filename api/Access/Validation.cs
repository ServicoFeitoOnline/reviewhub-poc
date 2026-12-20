using System.Net.Mail;
using System.Text.RegularExpressions;
using ReviewHub.Domain;

namespace ReviewHub.Access;

public static partial class Validation
{
    public const int TextLimit = 120;
    public const int RuleLimit = 1600;
    private const int MaxEmailLength = 254;
    private const int MinimumPasswordLength = 12;
    private const int MaximumPasswordLength = 128;

    public static string Required(string? value, string label, int limit = TextLimit)
    {
        string? trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > limit)
            throw new DomainException($"Preencha {label} com até {limit} caracteres.");
        return trimmed;
    }

    public static string Email(string? value)
    {
        string email = Required(value, "o e-mail", MaxEmailLength).ToLowerInvariant();
        if (!MailAddress.TryCreate(email, out MailAddress? address) || address.Address != email)
            throw new DomainException("Informe um e-mail válido.");
        return email;
    }

    public static string Password(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length is < MinimumPasswordLength or > MaximumPasswordLength)
            throw new DomainException($"Use uma senha de {MinimumPasswordLength} a {MaximumPasswordLength} caracteres.");
        return password;
    }

    public static string? Optional(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : Required(key, "a identidade externa");

    [GeneratedRegex("^[a-z][a-z0-9-]{1,39}$")]
    public static partial Regex Slug();

    [GeneratedRegex(@"^[\w-][\w.-]*(/[\w-][\w.-]*)+$")]
    public static partial Regex Repository();
}
