using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ReviewHub;
using ReviewHub.Access;
using ReviewHub.Data;
using ReviewHub.Delivery;
using ReviewHub.Integrations;
using ReviewHub.Reviews;

const int maxRequestBytes = 2 * 1024 * 1024;
const int signInLimitPerMinute = 30;
const int sessionHours = 8;
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
RunMode mode = new(builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("LocalAccess"));
string? connection = builder.Configuration.GetConnectionString("ReviewHub");
if (string.IsNullOrWhiteSpace(connection))
    throw new InvalidOperationException("Configure a conexão PostgreSQL em ConnectionStrings__ReviewHub. Consulte o README.");

builder.WebHost.ConfigureKestrel(server =>
{
    server.AddServerHeader = false;
    server.Limits.MaxRequestBodySize = maxRequestBytes;
});
builder.Services.AddSingleton(mode);
builder.Services.AddDbContext<ReviewDb>(options => options.UseNpgsql(connection));
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false)));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IPasswordHasher<Account>, PasswordHasher<Account>>();
builder.Services.AddScoped<Session>();
builder.Services.AddScoped<Administration>();
builder.Services.AddScoped<WorkspaceQuery>();
builder.Services.AddScoped<Mailer>();
builder.Services.AddScoped<RepositorySync>();
builder.Services.AddReviewIntegrations();
builder.Services.AddHostedService<DeliveryWorker>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = mode.Local ? "ReviewHub.Local" : "ReviewHub.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = mode.Local ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(sessionHours);
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(HttpApi.LoginPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = signInLimitPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

WebApplication app = builder.Build();
await app.DatabaseAsync(mode);
app.Use(HttpApi.Guard);
app.UseRateLimiter();
app.UseAuthentication();
app.UseStaticFiles();
app.MapReviewHub();
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");
await app.RunAsync();
