using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

// O PostgreSQL guarda os códigos numéricos, e a API expõe os nomes JSON.
public enum EstadoRevisao
{
    [JsonStringEnumMemberName("approved")] Aprovado = 0,
    [JsonStringEnumMemberName("blocked")] Bloqueado = 1,
    [JsonStringEnumMemberName("warning")] Aviso = 2,
    [JsonStringEnumMemberName("pending")] Pendente = 3
}
