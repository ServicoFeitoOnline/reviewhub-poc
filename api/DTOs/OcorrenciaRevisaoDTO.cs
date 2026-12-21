namespace ReviewHub.DTOs;

public sealed record OcorrenciaRevisaoDTO(
    string Codigo,
    string Titulo,
    string Detalhe,
    string Arquivo,
    int Linha,
    string Sugestao,
    string? CodigoFonte = null);
