using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public enum TipoEvento
{
    [JsonStringEnumMemberName("review")] Revisao = 0,
    [JsonStringEnumMemberName("exception")] Excecao = 1,
    [JsonStringEnumMemberName("approval")] Aprovacao = 2,
    [JsonStringEnumMemberName("warning")] Aviso = 3,
    [JsonStringEnumMemberName("email")] Email = 4,
    [JsonStringEnumMemberName("commit")] Commit = 5
}
