using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public enum AcaoRevisao
{
    [JsonStringEnumMemberName("request")] Solicitar = 0,
    [JsonStringEnumMemberName("accept")] Aceitar = 1,
    [JsonStringEnumMemberName("reject")] Recusar = 2,
    [JsonStringEnumMemberName("ignore")] Ignorar = 3,
    [JsonStringEnumMemberName("fix")] Corrigir = 4,
    [JsonStringEnumMemberName("commit")] Commit = 5,
    [JsonStringEnumMemberName("retry")] TentarNovamente = 6,
    [JsonStringEnumMemberName("manual")] Manual = 7
}
