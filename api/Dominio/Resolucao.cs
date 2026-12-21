using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public enum Resolucao
{
    [JsonStringEnumMemberName("requested")] Solicitada = 0,
    [JsonStringEnumMemberName("accepted")] Aceita = 1,
    [JsonStringEnumMemberName("rejected")] Recusada = 2,
    [JsonStringEnumMemberName("ignored")] Ignorada = 3,
    [JsonStringEnumMemberName("manual")] Manual = 4
}
