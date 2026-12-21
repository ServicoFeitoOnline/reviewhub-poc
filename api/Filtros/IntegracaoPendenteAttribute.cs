using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ReviewHub.Filtros;

// Interrompe as rotas externas antes de ler credenciais, eventos ou resultados de CI.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class IntegracaoPendenteAttribute : Attribute, IAsyncResourceFilter
{
    public Task OnResourceExecutionAsync(ResourceExecutingContext contexto, ResourceExecutionDelegate proximo)
    {
        contexto.Result = new ObjectResult(new { message = "Aguarda implementação." })
        {
            StatusCode = StatusCodes.Status501NotImplemented
        };

        return Task.CompletedTask;
    }
}
