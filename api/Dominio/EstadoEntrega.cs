using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

public enum EstadoEntrega
{
    [JsonStringEnumMemberName("waiting")] Aguardando,
    [JsonStringEnumMemberName("delivered")] Concluida,
    [JsonStringEnumMemberName("failed")] Falhou,
    [JsonStringEnumMemberName("local")] Local,
    [JsonStringEnumMemberName("superseded")] Substituida
}
