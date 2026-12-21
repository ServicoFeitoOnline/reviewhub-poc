using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using ReviewHub;
using ReviewHub.Controllers;
using ReviewHub.Dados;
using ReviewHub.Dominio;
using ReviewHub.Filtros;
using ReviewHub.Integracoes;
using ReviewHub.Middlewares;
using ReviewHub.Repositorios;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos;
using ReviewHub.Servicos.Interfaces;

const int limiteBytesRequisicao = 2 * 1024 * 1024;
const int limiteLoginsPorMinuto = 30;
const int duracaoSessaoHoras = 8;

WebApplicationBuilder construtor = WebApplication.CreateBuilder(args);
IConfiguration configuracao = construtor.Configuration;
ModoExecucao modo = new(construtor.Environment.IsDevelopment() && configuracao.GetValue<bool>("LocalAccess"));
string? conexao = configuracao.GetConnectionString("ReviewHub");
if (string.IsNullOrWhiteSpace(conexao))
    throw new InvalidOperationException("Configure a conexão PostgreSQL em ConnectionStrings__ReviewHub. Consulte o README.");

construtor.WebHost.ConfigureKestrel(servidor =>
{
    servidor.AddServerHeader = false;
    servidor.Limits.MaxRequestBodySize = limiteBytesRequisicao;
});

IServiceCollection servicos = construtor.Services;
servicos.AddSingleton(modo);
servicos.AddSingleton(_ => NpgsqlDataSource.Create(conexao));
servicos.AddScoped(provedor => provedor.GetRequiredService<NpgsqlDataSource>().CreateConnection());

servicos.AddScoped<IRepositorioContas, RepositorioContas>();
servicos.AddScoped<IRepositorioSenhas, RepositorioSenhas>();
servicos.AddScoped<IRepositorioProjetos, RepositorioProjetos>();
servicos.AddScoped<IRepositorioRevisoes, RepositorioRevisoes>();
servicos.AddScoped<IRepositorioPipelines, RepositorioPipelines>();
servicos.AddScoped<IRepositorioEntregas, RepositorioEntregas>();

servicos.AddScoped<IPasswordHasher<Conta>, PasswordHasher<Conta>>();
servicos.AddScoped<IServicoPermissoes, ServicoPermissoes>();
servicos.AddScoped<IServicoSessao, ServicoSessao>();
servicos.AddScoped<IServicoContas, ServicoContas>();
servicos.AddScoped<IServicoSenhas, ServicoSenhas>();
servicos.AddScoped<IServicoProjetos, ServicoProjetos>();
servicos.AddScoped<IServicoConexoes, ServicoConexoes>();
servicos.AddScoped<IServicoRevisoes, ServicoRevisoes>();
servicos.AddScoped<IServicoPainel, ServicoPainel>();
servicos.AddScoped<IServicoPipeline, ServicoPipeline>();
servicos.AddScoped<IServicoWebhook, ServicoWebhook>();
servicos.AddScoped<IServicoEntregas, ServicoEntregas>();
servicos.AddScoped<IServicoSincronizacao, ServicoSincronizacao>();
servicos.AddScoped<IServicoEmail, ServicoEmail>();
servicos.AdicionarIntegracoes();
// O processamento em segundo plano permanece desligado enquanto as integrações estão pendentes.

servicos.AddControllers(opcoes =>
{
    opcoes.Filters.Add<FiltroSessao>();
    opcoes.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
}).AddJsonOptions(opcoes =>
{
    opcoes.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false));
}).ConfigureApiBehaviorOptions(opcoes =>
{
    opcoes.InvalidModelStateResponseFactory = _ => new BadRequestObjectResult(new { message = "Requisição inválida." });
});

servicos.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(opcoes =>
{
    opcoes.Cookie.Name = modo.Local ? "ReviewHub.Local" : "ReviewHub.Session";
    opcoes.Cookie.HttpOnly = true;
    opcoes.Cookie.SameSite = SameSiteMode.Strict;
    opcoes.Cookie.SecurePolicy = modo.Local ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    opcoes.ExpireTimeSpan = TimeSpan.FromHours(duracaoSessaoHoras);
});
servicos.AddRateLimiter(opcoes =>
{
    opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opcoes.AddPolicy(SessaoController.PoliticaLogin, contexto => RateLimitPartition.GetFixedWindowLimiter(
        contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limiteLoginsPorMinuto,
            Window = TimeSpan.FromMinutes(1)
        }));
});

WebApplication aplicacao = construtor.Build();
await aplicacao.InicializarBancoAsync(modo);
aplicacao.UseMiddleware<TratamentoErros>();
aplicacao.UseMiddleware<ProtecaoRequisicao>();
aplicacao.UseRouting();
aplicacao.UseRateLimiter();
aplicacao.UseAuthentication();
aplicacao.UseStaticFiles();
aplicacao.MapControllers();
aplicacao.MapFallback("/api/{**caminho}", () => Results.NotFound());
aplicacao.MapFallbackToFile("index.html");
await aplicacao.RunAsync();
