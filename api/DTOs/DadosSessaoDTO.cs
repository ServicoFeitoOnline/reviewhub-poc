using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record DadosSessaoDTO(
    [property: JsonPropertyName("authenticated")] bool Autenticado,
    [property: JsonPropertyName("localAccounts")] IReadOnlyList<ContaLocalDTO> ContasLocais);
