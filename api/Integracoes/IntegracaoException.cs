namespace ReviewHub.Integracoes;

public sealed class IntegracaoException(string mensagem) : Exception(mensagem);
