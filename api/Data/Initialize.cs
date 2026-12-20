using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using ReviewHub.Access;
using ReviewHub.Data.Seed;

namespace ReviewHub.Data;

public static class Initialize
{
    public static async Task DatabaseAsync(this WebApplication app, RunMode mode)
    {
        using IServiceScope scope = app.Services.CreateScope();
        ReviewDb db = scope.ServiceProvider.GetRequiredService<ReviewDb>();
        // Evita consultar o histórico de migrações antes de a tabela existir no PostgreSQL.
        await db.GetService<IHistoryRepository>().CreateIfNotExistsAsync();
        await db.Database.MigrateAsync();

        // Duas inicializações simultâneas não podem executar a carga em paralelo.
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtext('reviewhub.bootstrap'))");

        if (await db.Accounts.AnyAsync())
        {
            bool hasLocalAccounts = await db.Accounts.AnyAsync(user => user.PasswordHash == null);
            if (mode.Local != hasLocalAccounts)
                throw new InvalidOperationException("O banco selecionado pertence a outro ambiente.");
        }
        else if (await db.Projects.AnyAsync() || await db.Reports.AnyAsync() || await db.Deliveries.AnyAsync())
        {
            throw new InvalidOperationException("O banco já possui dados sem contas. Verifique a conexão antes da carga inicial.");
        }
        else if (mode.Local)
        {
            await LocalSeed.InsertAsync(db);
        }
        else
        {
            IPasswordHasher<Account> hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>();
            Account admin = new()
            {
                Id = "admin", Name = "Administrador", Role = Role.Admin, AllProjects = true,
                Email = Validation.Email(app.Configuration["Bootstrap:Email"])
            };
            string password = Validation.Password(app.Configuration["Bootstrap:Password"]);
            admin.PasswordHash = hasher.HashPassword(admin, password);
            db.Accounts.Add(admin);
            await db.SaveChangesAsync();
        }

        await transaction.CommitAsync();
    }
}
