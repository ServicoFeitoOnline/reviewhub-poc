using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record LeituraNotificacoesDTO([property: JsonPropertyName("through")] DateTimeOffset? Ate);
