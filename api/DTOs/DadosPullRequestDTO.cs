namespace ReviewHub.DTOs;

public sealed record DadosPullRequestDTO(
    int IdExterno,
    string Titulo,
    string Branch,
    string Destino,
    string Sha,
    string ChaveAutor,
    string Url,
    string Diff,
    IReadOnlyList<string>? TestesRelacionados = null,
    string? ErroDiff = null);
