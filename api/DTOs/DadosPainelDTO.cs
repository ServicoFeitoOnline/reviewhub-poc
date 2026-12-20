using System.Text.Json.Serialization;

namespace ReviewHub.DTOs;

public sealed record DadosPainelDTO(
    [property: JsonPropertyName("user")] UsuarioPainelDTO Usuario,
    [property: JsonPropertyName("projects")] IReadOnlyList<ProjetoPainelDTO> Projetos,
    [property: JsonPropertyName("reviews")] IReadOnlyList<RevisaoPainelDTO> Revisoes,
    [property: JsonPropertyName("accounts")] IReadOnlyList<ContaPainelDTO> Contas,
    [property: JsonPropertyName("branches")] IReadOnlyList<BranchPainelDTO> Branches,
    [property: JsonPropertyName("jobs")] IReadOnlyList<EntregaPainelDTO> Entregas);
