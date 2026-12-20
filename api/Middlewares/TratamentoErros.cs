using System.Text.Json;
using Npgsql;
using ReviewHub.Dominio;
using ReviewHub.Integracoes;

namespace ReviewHub.Middlewares;

public sealed class TratamentoErros(RequestDelegate proximo, ILogger<TratamentoErros> logger)
{
    public async Task InvokeAsync(HttpContext contexto)
    {
        try
        {
            await proximo(contexto);
        }
        catch (Exception erro) when (!contexto.Response.HasStarted && !contexto.RequestAborted.IsCancellationRequested)
        {
            (int codigo, string mensagem) = Traduzir(erro);
            if (codigo == StatusCodes.Status500InternalServerError)
                logger.LogError("Erro em {Caminho} ({Categoria}).", contexto.Request.Path, erro.GetType().Name);

            contexto.Response.StatusCode = codigo;
            await contexto.Response.WriteAsJsonAsync(new { message = mensagem });
        }
    }

    private static (int Codigo, string Mensagem) Traduzir(Exception erro) => erro switch
    {
        RegraNegocioException => (StatusCodes.Status400BadRequest, erro.Message),
        BadHttpRequestException => (StatusCodes.Status400BadRequest, "Requisição inválida."),
        JsonException or InvalidDataException => (StatusCodes.Status400BadRequest, "Conteúdo inválido."),
        UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Assinatura inválida."),
        AcessoNegadoException => (StatusCodes.Status403Forbidden, "Seu perfil não permite essa ação."),
        NaoEncontradoException => (StatusCodes.Status404NotFound, "Registro não encontrado."),
        IntegracaoException => (StatusCodes.Status422UnprocessableEntity, erro.Message),
        DadosDesatualizadosException =>
            (StatusCodes.Status409Conflict, "Os dados mudaram. Confira a versão atual antes de tentar novamente."),
        PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation } =>
            (StatusCodes.Status409Conflict, "Não foi possível salvar. Confira os dados e tente novamente."),
        _ => (StatusCodes.Status500InternalServerError, "Não foi possível concluir a solicitação.")
    };
}
