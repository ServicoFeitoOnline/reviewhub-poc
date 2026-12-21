using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public enum Perfil
{
    [JsonStringEnumMemberName("admin")] Administrador,
    [JsonStringEnumMemberName("author")] Solicitante,
    [JsonStringEnumMemberName("manager")] Gestor
}
