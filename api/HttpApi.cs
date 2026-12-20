using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using ReviewHub.Access;
using ReviewHub.Data;
using ReviewHub.Delivery;
using ReviewHub.Domain;
using ReviewHub.Integrations;
using ReviewHub.Reviews;

namespace ReviewHub;

public static class HttpApi
{
    public const string LoginPolicy = "login";

    public static void MapReviewHub(this WebApplication app)
    {
        app.MapPost("/api/hooks/{id}/repository", Hooks.Repository);
        app.MapPost("/api/hooks/{id}/ci", Hooks.Pipeline);
        app.MapGet("/api/hooks/{id}/ci/{externalId:int}/{sha}", Hooks.Gate);

        RouteGroupBuilder api = app.MapGroup("/api");
        api.MapGet("/session", (Session session, CancellationToken ct) => session.Describe(ct));
        api.MapPost("/session", (Session session, Login login, CancellationToken ct) =>
            session.SignIn(login, ct)).RequireRateLimiting(LoginPolicy);
        api.MapDelete("/session", async (HttpContext context) =>
        {
            await context.SignOutAsync();
            return Results.NoContent();
        });

        RouteGroupBuilder members = api.MapGroup("").AddEndpointFilter(async (invocation, next) =>
        {
            HttpContext context = invocation.HttpContext;
            Session session = context.RequestServices.GetRequiredService<Session>();
            if (!await session.Load(context.RequestAborted)) return Results.Unauthorized();
            return await next(invocation);
        });
        members.MapGet("/workspace", (WorkspaceQuery query, CancellationToken ct) => query.Read(ct));
        members.MapPost("/reviews", ReviewCommands.Create);
        members.MapPost("/reviews/{id:int}/actions", ReviewCommands.Decide);
        members.MapPost("/notifications/read", async (Session session, ReviewDb db, CancellationToken ct) =>
        {
            session.Current.ReadThrough = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
        members.MapPost("/accounts", (Administration admin, AccountEdit input, CancellationToken ct) =>
            admin.SaveAccount(null, input, ct));
        members.MapPut("/accounts/{id}", (Administration admin, string id, AccountEdit input, CancellationToken ct) =>
            admin.SaveAccount(id, input, ct));
        members.MapPost("/projects", (Administration admin, ProjectEdit input, CancellationToken ct) =>
            admin.SaveProject(input, ct));
        members.MapPut("/projects/{id}/rules/{code}",
            (Administration admin, string id, string code, RuleEdit input, CancellationToken ct) =>
                admin.SaveRule(id, code, input, ct));
        members.MapPost("/deliveries/{id:long}/retry", DeliveryWorker.Retry);
    }

    public static async Task Guard(HttpContext context, RequestDelegate next)
    {
        HttpRequest request = context.Request;
        RunMode mode = context.RequestServices.GetRequiredService<RunMode>();
        if (!mode.Accepts(context))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "same-origin";
        context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'";
        if (request.Path.StartsWithSegments("/api"))
        {
            context.Response.Headers.CacheControl = "no-store";
            // Requisições com cookie devem partir do cliente da mesma origem. Hooks têm autenticação própria.
            if (!HttpMethods.IsGet(request.Method) && !request.Path.StartsWithSegments("/api/hooks") &&
                request.Headers["X-ReviewHub"] != "web")
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
        }

        try
        {
            await next(context);
        }
        catch (Exception error) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            (int status, string message) = error switch
            {
                DomainException => (StatusCodes.Status400BadRequest, error.Message),
                BadHttpRequestException invalid => (invalid.StatusCode, "Requisição inválida."),
                JsonException or InvalidDataException => (StatusCodes.Status400BadRequest, "Conteúdo inválido."),
                UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Assinatura inválida."),
                ForbiddenException => (StatusCodes.Status403Forbidden, "Seu perfil não permite essa ação."),
                ProviderException => (StatusCodes.Status422UnprocessableEntity, error.Message),
                DbUpdateConcurrencyException or StaleDataException =>
                    (StatusCodes.Status409Conflict, "Os dados mudaram. Confira a versão atual antes de tentar novamente."),
                DbUpdateException => (StatusCodes.Status409Conflict, "Não foi possível salvar. Confira os dados e tente novamente."),
                _ => (StatusCodes.Status500InternalServerError, "Não foi possível concluir a solicitação.")
            };
            if (status >= StatusCodes.Status500InternalServerError || error is DbUpdateException)
                context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("ReviewHub")
                    .LogError("Erro em {Path} ({Category}).", request.Path, error.GetType().Name);

            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new { message });
        }
    }
}
