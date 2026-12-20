using System.Net;
using ReviewHub.Dominio;

namespace ReviewHub.Middlewares;

public sealed class ProtecaoRequisicao(RequestDelegate proximo, ModoExecucao modo)
{
    public async Task InvokeAsync(HttpContext contexto)
    {
        HttpRequest requisicao = contexto.Request;
        if (modo.Local && !OrigemLocal(contexto))
        {
            contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        IHeaderDictionary cabecalhos = contexto.Response.Headers;
        cabecalhos.XContentTypeOptions = "nosniff";
        cabecalhos["Referrer-Policy"] = "same-origin";
        cabecalhos.ContentSecurityPolicy = "default-src 'self'; style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'";

        if (requisicao.Path.StartsWithSegments("/api"))
        {
            cabecalhos.CacheControl = "no-store";
            // Os webhooks têm autenticação própria. O Angular envia este cabeçalho junto com o cookie.
            if (!HttpMethods.IsGet(requisicao.Method) && !requisicao.Path.StartsWithSegments("/api/hooks") &&
                requisicao.Headers["X-ReviewHub"] != "web")
            {
                contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
        }
        await proximo(contexto);
    }

    private static bool OrigemLocal(HttpContext contexto)
    {
        IPAddress? ip = contexto.Connection.RemoteIpAddress;
        return ip is not null && IPAddress.IsLoopback(ip) &&
            contexto.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]";
    }
}
