namespace ReviewHub;

public sealed class RegraNegocioException(string mensagem) : Exception(mensagem);
public sealed class AcessoNegadoException : Exception;
public sealed class DadosDesatualizadosException : Exception;
public sealed class NaoEncontradoException : Exception;
public sealed class FalhaAnaliseException(string mensagem, Exception causa) : Exception(mensagem, causa);
