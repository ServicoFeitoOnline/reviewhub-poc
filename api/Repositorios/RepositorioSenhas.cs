using Dapper;
using Npgsql;
using ReviewHub.Dominio;
using ReviewHub.Repositorios.Interfaces;

namespace ReviewHub.Repositorios;

public sealed class RepositorioSenhas(NpgsqlConnection conexao) : IRepositorioSenhas
{
    public async Task<bool> RegistrarLinkAsync(Conta conta, byte[] hash, TimeSpan validade, CancellationToken token)
    {
        const string sql = """
            UPDATE "Accounts"
               SET "PasswordLinkHash" = @Hash,
                   "PasswordLinkExpiresAt" = CURRENT_TIMESTAMP + @Validade
             WHERE "Id" = @Id
               AND "Stamp" = @Versao
               AND "Active"
               AND NOT "Local"
            """;

        CommandDefinition comando = new(sql, new
        {
            conta.Id,
            conta.Versao,
            Hash = hash,
            Validade = validade
        }, cancellationToken: token);

        return await conexao.ExecuteAsync(comando) == 1;
    }

    public Task<string?> ObterIdPorLinkAsync(byte[] hash, CancellationToken token)
    {
        const string sql = """
            SELECT "Id"
              FROM "Accounts"
             WHERE "PasswordLinkHash" = @Hash
               AND "PasswordLinkExpiresAt" > CURRENT_TIMESTAMP
               AND "Active"
               AND NOT "Local"
            """;

        CommandDefinition comando = new(sql, new { Hash = hash }, cancellationToken: token);
        return conexao.QuerySingleOrDefaultAsync<string>(comando);
    }

    public async Task<bool> SalvarSenhaAsync(
        Conta conta,
        string novaSenhaHash,
        byte[]? hashDoLink,
        CancellationToken token)
    {
        // A mesma atualização invalida o link e as sessões, inclusive em envios simultâneos.
        const string sql = """
            UPDATE "Accounts"
               SET "PasswordHash" = @NovaSenhaHash,
                   "PasswordLinkHash" = NULL,
                   "PasswordLinkExpiresAt" = NULL,
                   "Stamp" = gen_random_uuid()
             WHERE "Id" = @Id
               AND "Stamp" = @Versao
               AND "Active"
               AND NOT "Local"
               AND (
                    (CAST(@HashDoLink AS bytea) IS NULL AND "PasswordHash" IS NOT NULL)
                    OR ("PasswordLinkHash" = @HashDoLink AND "PasswordLinkExpiresAt" > CURRENT_TIMESTAMP)
               )
            """;

        CommandDefinition comando = new(sql, new
        {
            conta.Id,
            conta.Versao,
            NovaSenhaHash = novaSenhaHash,
            HashDoLink = hashDoLink
        }, cancellationToken: token);

        return await conexao.ExecuteAsync(comando) == 1;
    }
}
