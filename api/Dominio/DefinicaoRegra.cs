namespace ReviewHub.Dominio;

public sealed record DefinicaoRegra(
    string Codigo, string Titulo, OrigemVerificacao Origem, bool Bloqueante, string Descricao);
