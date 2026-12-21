using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public enum TipoEntrega
{
    [JsonStringEnumMemberName("sync")] Sincronizacao,
    [JsonStringEnumMemberName("analyze")] Analise,
    [JsonStringEnumMemberName("status")] Status,
    [JsonStringEnumMemberName("email")] Email
}
