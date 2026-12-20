using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ReviewHub.Data;
using ReviewHub.Domain;

namespace ReviewHub.Access;

public sealed record Login(string? Email, string? Password, string? LocalId);

public sealed class Session(ReviewDb db, IHttpContextAccessor accessor, IPasswordHasher<Account> hasher, RunMode mode)
{
    private const string SecurityStamp = "stamp";
    private HttpContext Context => accessor.HttpContext!;
    public Account Current { get; private set; } = null!;

    public async Task<bool> Load(CancellationToken token)
    {
        string? id = Context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        string? stamp = Context.User.FindFirstValue(SecurityStamp);
        if (id is null || stamp is null) return false;

        Account? account = await db.Accounts.FindAsync([id], token);
        if (account is not { Active: true } || account.Stamp.ToString() != stamp) return false;
        Current = account;
        return true;
    }

    public async Task<IResult> Describe(CancellationToken token)
    {
        bool authenticated = await Load(token);
        List<LocalAccount> localAccounts = mode.Local
            ? await db.Accounts.Where(user => user.Active && user.PasswordHash == null)
                .OrderBy(user => user.Name)
                .Select(user => new LocalAccount(user.Id, user.Name, user.Role)).ToListAsync(token)
            : [];

        return Results.Ok(new { authenticated, localAccounts });
    }

    public async Task<IResult> SignIn(Login login, CancellationToken token)
    {
        Account? account = null;
        if (mode.Local && login.LocalId is not null)
        {
            account = await db.Accounts.SingleOrDefaultAsync(
                user => user.Id == login.LocalId && user.PasswordHash == null, token);
        }
        else if (!string.IsNullOrWhiteSpace(login.Email) && !string.IsNullOrWhiteSpace(login.Password))
        {
            string email = login.Email.Trim().ToLowerInvariant();
            account = await db.Accounts.SingleOrDefaultAsync(user => user.Email == email, token);
            if (account?.PasswordHash is null ||
                hasher.VerifyHashedPassword(account, account.PasswordHash, login.Password) == PasswordVerificationResult.Failed)
                return Results.Unauthorized();
        }

        if (account is not { Active: true }) return Results.Unauthorized();
        ClaimsIdentity identity = new([
            new Claim(ClaimTypes.NameIdentifier, account.Id),
            new Claim(SecurityStamp, account.Stamp.ToString())
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        await Context.SignInAsync(new ClaimsPrincipal(identity));
        return Results.NoContent();
    }

    public void RequireOwner()
    {
        if (!Current.IsOwner) throw new ForbiddenException();
    }
}

public sealed class ForbiddenException : Exception;
public sealed class StaleDataException : Exception;
public sealed record LocalAccount(string Id, string Name, Role Role);

public sealed record RunMode(bool Local)
{
    public bool Accepts(HttpContext context)
    {
        if (!Local) return true;
        IPAddress? ip = context.Connection.RemoteIpAddress;
        return ip is not null && IPAddress.IsLoopback(ip)
            && context.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]";
    }
}
