using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Filtros;

public sealed class FiltroSessao(IServicoSessao sessao) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext contexto)
    {
        HttpContext http = contexto.HttpContext;
        if (http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null) return;

        // A versão do cookie deixa de valer quando a conta ou suas permissões mudam.
        if (!await sessao.CarregarAsync(http.User, http.RequestAborted))
            contexto.Result = new UnauthorizedResult();
    }
}
