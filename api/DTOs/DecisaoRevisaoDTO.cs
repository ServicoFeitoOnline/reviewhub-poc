using System.Text.Json.Serialization;
using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

public sealed record DecisaoRevisaoDTO(
    [property: JsonPropertyName("version")] int Versao,
    string Sha,
    [property: JsonPropertyName("action"), JsonRequired] AcaoRevisao Acao,
    [property: JsonPropertyName("findingId")] string? VerificacaoId,
    [property: JsonPropertyName("reason")] string? Motivo);
