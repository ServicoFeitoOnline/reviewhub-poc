namespace ReviewHub.Dominio;

public sealed class RegraNegocioException(string mensagem) : Exception(mensagem);
