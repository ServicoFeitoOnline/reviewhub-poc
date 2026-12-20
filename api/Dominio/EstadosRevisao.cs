using System.Text.Json.Serialization;

namespace ReviewHub.Dominio;

// O banco grava os códigos numéricos. O Angular usa os nomes JSON das opções.
public enum EstadoRevisao
{
    [JsonStringEnumMemberName("approved")] Aprovado = 0,
    [JsonStringEnumMemberName("blocked")] Bloqueado = 1,
    [JsonStringEnumMemberName("warning")] Aviso = 2,
    [JsonStringEnumMemberName("pending")] Pendente = 3
}

public enum OrigemVerificacao
{
    CI = 0,
    IA = 1
}

public enum Resolucao
{
    [JsonStringEnumMemberName("requested")] Solicitada = 0,
    [JsonStringEnumMemberName("accepted")] Aceita = 1,
    [JsonStringEnumMemberName("rejected")] Recusada = 2,
    [JsonStringEnumMemberName("ignored")] Ignorada = 3
}

public enum AcaoRevisao
{
    [JsonStringEnumMemberName("request")] Solicitar = 0,
    [JsonStringEnumMemberName("accept")] Aceitar = 1,
    [JsonStringEnumMemberName("reject")] Recusar = 2,
    [JsonStringEnumMemberName("ignore")] Ignorar = 3,
    [JsonStringEnumMemberName("fix")] Corrigir = 4,
    [JsonStringEnumMemberName("commit")] Commit = 5,
    [JsonStringEnumMemberName("retry")] TentarNovamente = 6
}

public enum TipoEvento
{
    [JsonStringEnumMemberName("review")] Revisao = 0,
    [JsonStringEnumMemberName("exception")] Excecao = 1,
    [JsonStringEnumMemberName("approval")] Aprovacao = 2,
    [JsonStringEnumMemberName("warning")] Aviso = 3,
    [JsonStringEnumMemberName("email")] Email = 4,
    [JsonStringEnumMemberName("commit")] Commit = 5
}
