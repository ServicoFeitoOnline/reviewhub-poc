using ReviewHub.Dominio;

namespace ReviewHub.Dados;

internal static class PerfilBanco
{
    internal static string ParaTexto(Perfil perfil) => perfil switch
    {
        Perfil.Administrador => "Admin",
        Perfil.Solicitante => "Author",
        Perfil.Gestor => "Manager",
        _ => throw new ArgumentOutOfRangeException(nameof(perfil))
    };

    internal static Perfil DoTexto(string texto) => texto switch
    {
        "Admin" => Perfil.Administrador,
        "Author" => Perfil.Solicitante,
        "Manager" => Perfil.Gestor,
        _ => throw new InvalidDataException("Perfil desconhecido no banco.")
    };
}
