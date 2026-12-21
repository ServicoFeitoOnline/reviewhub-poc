using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Npgsql;
using ReviewHub.Dados;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;

namespace ReviewHub.Repositorios;

public sealed class RepositorioContas(NpgsqlConnection conexao) : IRepositorioContas
{
    private static readonly JsonSerializerOptions OpcoesPerfil = new()
    {
        Converters = { new JsonStringEnumConverter<Perfil>(allowIntegerValues: false) }
    };

    public async Task<Conta?> ObterAsync(string id, CancellationToken token)
    {
        const string sql = """
            SELECT "Id",
                   "Name" AS "Nome",
                   "Email",
                   "Role" AS "Perfil",
                   "AllProjects" AS "TodosProjetos",
                   "ProjectIds" AS "ProjetosIds",
                   "ProjectRoles"::text AS "PerfilPorProjeto",
                   "Active" AS "Ativo",
                   "Local",
                   "PasswordHash" AS "SenhaHash",
                   "GitLab",
                   "Bitbucket",
                   "Stamp" AS "Versao",
                   "ReadThrough" AS "LeuAte"
              FROM "Accounts"
             WHERE "Id" = @Id
            """;

        CommandDefinition comando = new(sql, new { Id = id }, cancellationToken: token);
        ContaBancoDTO? conta = await conexao.QuerySingleOrDefaultAsync<ContaBancoDTO>(comando);
        return conta is null ? null : MapearConta(conta);
    }

    public async Task<Conta?> ObterPorEmailAsync(string email, CancellationToken token)
    {
        const string sql = """
            SELECT "Id",
                   "Name" AS "Nome",
                   "Email",
                   "Role" AS "Perfil",
                   "AllProjects" AS "TodosProjetos",
                   "ProjectIds" AS "ProjetosIds",
                   "ProjectRoles"::text AS "PerfilPorProjeto",
                   "Active" AS "Ativo",
                   "Local",
                   "PasswordHash" AS "SenhaHash",
                   "GitLab",
                   "Bitbucket",
                   "Stamp" AS "Versao",
                   "ReadThrough" AS "LeuAte"
              FROM "Accounts"
             WHERE "Email" = @Email
            """;

        CommandDefinition comando = new(sql, new { Email = email }, cancellationToken: token);
        ContaBancoDTO? conta = await conexao.QuerySingleOrDefaultAsync<ContaBancoDTO>(comando);
        return conta is null ? null : MapearConta(conta);
    }

    public async Task<List<Conta>> ListarLocaisAtivasAsync(CancellationToken token)
    {
        const string sql = """
            SELECT "Id",
                   "Name" AS "Nome",
                   "Email",
                   "Role" AS "Perfil",
                   "AllProjects" AS "TodosProjetos",
                   "ProjectIds" AS "ProjetosIds",
                   "ProjectRoles"::text AS "PerfilPorProjeto",
                   "Active" AS "Ativo",
                   "Local",
                   "PasswordHash" AS "SenhaHash",
                   "GitLab",
                   "Bitbucket",
                   "Stamp" AS "Versao",
                   "ReadThrough" AS "LeuAte"
              FROM "Accounts"
             WHERE "Active"
               AND "Local"
               AND "PasswordHash" IS NULL
             ORDER BY "Name"
            """;

        CommandDefinition comando = new(sql, cancellationToken: token);
        IEnumerable<ContaBancoDTO> contas = await conexao.QueryAsync<ContaBancoDTO>(comando);
        return contas.Select(MapearConta).ToList();
    }

    public async Task<Dictionary<string, Conta>> ListarPorIdAsync(CancellationToken token)
    {
        const string sql = """
            SELECT "Id",
                   "Name" AS "Nome",
                   "Email",
                   "Role" AS "Perfil",
                   "AllProjects" AS "TodosProjetos",
                   "ProjectIds" AS "ProjetosIds",
                   "ProjectRoles"::text AS "PerfilPorProjeto",
                   "Active" AS "Ativo",
                   "Local",
                   "PasswordHash" AS "SenhaHash",
                   "GitLab",
                   "Bitbucket",
                   "Stamp" AS "Versao",
                   "ReadThrough" AS "LeuAte"
              FROM "Accounts"
            """;

        CommandDefinition comando = new(sql, cancellationToken: token);
        IEnumerable<ContaBancoDTO> contas = await conexao.QueryAsync<ContaBancoDTO>(comando);
        return contas.ToDictionary(conta => conta.Id, MapearConta);
    }

    public async Task<List<Conta>> BuscarAutoresAsync(string plataforma, string chave, CancellationToken token)
    {
        const string sql = """
            SELECT "Id",
                   "Name" AS "Nome",
                   "Email",
                   "Role" AS "Perfil",
                   "AllProjects" AS "TodosProjetos",
                   "ProjectIds" AS "ProjetosIds",
                   "ProjectRoles"::text AS "PerfilPorProjeto",
                   "Active" AS "Ativo",
                   "Local",
                   "PasswordHash" AS "SenhaHash",
                   "GitLab",
                   "Bitbucket",
                   "Stamp" AS "Versao",
                   "ReadThrough" AS "LeuAte"
              FROM "Accounts"
             WHERE "Active"
               AND ("Local" OR "PasswordHash" IS NOT NULL)
               AND ((@Plataforma = 'GitLab' AND lower("GitLab") = @Chave)
                 OR (@Plataforma = 'Bitbucket' AND lower("Bitbucket") = @Chave))
            """;

        CommandDefinition comando = new(sql, new
        {
            Plataforma = plataforma,
            Chave = chave.ToLowerInvariant()
        }, cancellationToken: token);

        IEnumerable<ContaBancoDTO> contas = await conexao.QueryAsync<ContaBancoDTO>(comando);
        return contas.Select(MapearConta).ToList();
    }

    public Task<bool> ExisteOutraComIdentidadeAsync(
        string? id, string email, string? gitLab, string? bitbucket, CancellationToken token)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM "Accounts"
                 WHERE "Id" IS DISTINCT FROM @Id
                   AND ("Email" = @Email OR "GitLab" = @GitLab OR "Bitbucket" = @Bitbucket)
            )
            """;

        CommandDefinition comando = new(sql, new
        {
            Id = id,
            Email = email,
            GitLab = gitLab,
            Bitbucket = bitbucket
        }, cancellationToken: token);

        return conexao.QuerySingleAsync<bool>(comando);
    }

    public Task InserirAsync(Conta conta, CancellationToken token, IDbTransaction? transacao = null)
    {
        const string sql = """
            INSERT INTO "Accounts" ("Id", "Name", "Email", "Role", "AllProjects", "ProjectIds",
                                    "ProjectRoles", "Active", "PasswordHash", "GitLab", "Bitbucket", "Stamp")
            VALUES (@Id, @Nome, @Email, @Perfil, @TodosProjetos, @ProjetosIds,
                    @PerfilPorProjeto::jsonb, @Ativo, @SenhaHash, @GitLab, @Bitbucket, @Versao)
            """;

        CommandDefinition comando = new(sql, new
        {
            conta.Id,
            conta.Nome,
            conta.Email,
            Perfil = PerfilBanco.ParaTexto(conta.Perfil),
            conta.TodosProjetos,
            conta.ProjetosIds,
            PerfilPorProjeto = JsonSerializer.Serialize(conta.PerfilPorProjeto, OpcoesPerfil),
            conta.Ativo,
            conta.SenhaHash,
            conta.GitLab,
            conta.Bitbucket,
            conta.Versao
        }, transacao, cancellationToken: token);

        return conexao.ExecuteAsync(comando);
    }

    public async Task AtualizarAsync(Conta conta, CancellationToken token)
    {
        const string sql = """
            UPDATE "Accounts"
               SET "Name" = @Nome,
                   "Email" = @Email,
                   "Role" = @Perfil,
                   "AllProjects" = @TodosProjetos,
                   "ProjectIds" = @ProjetosIds,
                   "ProjectRoles" = @PerfilPorProjeto::jsonb,
                   "Active" = @Ativo,
                   "PasswordHash" = @SenhaHash,
                   "PasswordLinkHash" = CASE WHEN "Email" = @Email AND @Ativo THEN "PasswordLinkHash" END,
                   "PasswordLinkExpiresAt" = CASE WHEN "Email" = @Email AND @Ativo THEN "PasswordLinkExpiresAt" END,
                   "GitLab" = @GitLab,
                   "Bitbucket" = @Bitbucket,
                   "Stamp" = gen_random_uuid()
             WHERE "Id" = @Id
               AND "Stamp" = @Versao
            RETURNING "Stamp"
            """;

        CommandDefinition comando = new(sql, new
        {
            conta.Id,
            conta.Nome,
            conta.Email,
            Perfil = PerfilBanco.ParaTexto(conta.Perfil),
            conta.TodosProjetos,
            conta.ProjetosIds,
            PerfilPorProjeto = JsonSerializer.Serialize(conta.PerfilPorProjeto, OpcoesPerfil),
            conta.Ativo,
            conta.SenhaHash,
            conta.GitLab,
            conta.Bitbucket,
            conta.Versao
        }, cancellationToken: token);

        conta.Versao = await conexao.QuerySingleOrDefaultAsync<Guid?>(comando)
            ?? throw new DadosDesatualizadosException();
    }

    public async Task RegistrarLeituraAsync(Conta conta, CancellationToken token)
    {
        const string sql = """
            UPDATE "Accounts"
               SET "ReadThrough" = GREATEST("ReadThrough", @LeuAte)
             WHERE "Id" = @Id
               AND "Stamp" = @Versao
            """;

        CommandDefinition comando = new(sql, new
        {
            conta.Id,
            conta.Versao,
            conta.LeuAte
        }, cancellationToken: token);

        if (await conexao.ExecuteAsync(comando) == 0)
        {
            throw new DadosDesatualizadosException();
        }
    }

    private static Conta MapearConta(ContaBancoDTO conta) => new()
    {
        Id = conta.Id,
        Nome = conta.Nome,
        Email = conta.Email,
        Perfil = PerfilBanco.DoTexto(conta.Perfil),
        TodosProjetos = conta.TodosProjetos,
        ProjetosIds = conta.ProjetosIds,
        PerfilPorProjeto = JsonSerializer.Deserialize<Dictionary<string, Perfil>>(
            conta.PerfilPorProjeto, OpcoesPerfil) ?? throw new InvalidDataException("Perfis de projeto inválidos."),
        Ativo = conta.Ativo,
        Local = conta.Local,
        SenhaHash = conta.SenhaHash,
        GitLab = conta.GitLab,
        Bitbucket = conta.Bitbucket,
        Versao = conta.Versao,
        LeuAte = conta.LeuAte
    };
}
