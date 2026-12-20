using System.Data;
using Dapper;
using Npgsql;
using ReviewHub.Dados;
using ReviewHub.Dominio;
using ReviewHub.Repositorios.Interfaces;

namespace ReviewHub.Repositorios;

public sealed class RepositorioContas(NpgsqlConnection conexao) : IRepositorioContas
{
    private const string Consulta = """
        SELECT "Id", "Name" AS "Nome", "Email", "Role" AS "Perfil",
               "AllProjects" AS "TodosProjetos", "ProjectIds" AS "ProjetosIds",
               "Active" AS "Ativo", "PasswordHash" AS "SenhaHash", "GitLab", "Bitbucket",
               "Stamp" AS "Versao", "ReadThrough" AS "LeuAte"
          FROM "Accounts"
        """;

    public async Task<Conta?> ObterAsync(string id, CancellationToken token)
    {
        const string sql = $"""
            {Consulta}
             WHERE "Id" = @Id
            """;
        CommandDefinition comando = new(sql, new { Id = id }, cancellationToken: token);
        LinhaConta? linha = await conexao.QuerySingleOrDefaultAsync<LinhaConta>(comando);
        return linha?.ParaConta();
    }

    public async Task<Conta?> ObterPorEmailAsync(string email, CancellationToken token)
    {
        const string sql = $"""
            {Consulta}
             WHERE "Email" = @Email
            """;
        CommandDefinition comando = new(sql, new { Email = email }, cancellationToken: token);
        LinhaConta? linha = await conexao.QuerySingleOrDefaultAsync<LinhaConta>(comando);
        return linha?.ParaConta();
    }

    public async Task<List<Conta>> ListarLocaisAtivasAsync(CancellationToken token)
    {
        const string sql = $"""
            {Consulta}
             WHERE "Active" AND "PasswordHash" IS NULL
             ORDER BY "Name"
            """;
        CommandDefinition comando = new(sql, cancellationToken: token);
        IEnumerable<LinhaConta> linhas = await conexao.QueryAsync<LinhaConta>(comando);
        return linhas.Select(linha => linha.ParaConta()).ToList();
    }

    public async Task<Dictionary<string, Conta>> ListarPorIdAsync(CancellationToken token)
    {
        CommandDefinition comando = new(Consulta, cancellationToken: token);
        IEnumerable<LinhaConta> linhas = await conexao.QueryAsync<LinhaConta>(comando);
        return linhas.ToDictionary(linha => linha.Id, linha => linha.ParaConta());
    }

    public async Task<List<Conta>> BuscarAutoresAsync(string plataforma, string chave, CancellationToken token)
    {
        const string sql = $"""
            {Consulta}
             WHERE "Active"
               AND ((@Plataforma = 'GitLab' AND lower("GitLab") = @Chave)
                 OR (@Plataforma = 'Bitbucket' AND lower("Bitbucket") = @Chave))
            """;
        CommandDefinition comando = new(sql,
            new { Plataforma = plataforma, Chave = chave.ToLowerInvariant() }, cancellationToken: token);
        IEnumerable<LinhaConta> linhas = await conexao.QueryAsync<LinhaConta>(comando);
        return linhas.Select(linha => linha.ParaConta()).ToList();
    }

    public Task<bool> ExisteOutraComIdentidadeAsync(
        string? id, string email, string? gitLab, string? bitbucket, CancellationToken token)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM "Accounts"
                 WHERE "Id" IS DISTINCT FROM @Id
                   AND ("Email" = @Email OR "GitLab" = @GitLab OR "Bitbucket" = @Bitbucket)
            )
            """;
        CommandDefinition comando = new(sql,
            new { Id = id, Email = email, GitLab = gitLab, Bitbucket = bitbucket }, cancellationToken: token);
        return conexao.QuerySingleAsync<bool>(comando);
    }

    public Task InserirAsync(Conta conta, CancellationToken token, IDbTransaction? transacao = null)
    {
        const string sql = """
            INSERT INTO "Accounts" ("Id", "Name", "Email", "Role", "AllProjects", "ProjectIds",
                                    "Active", "PasswordHash", "GitLab", "Bitbucket", "Stamp")
            VALUES (@Id, @Nome, @Email, @Perfil, @TodosProjetos, @ProjetosIds,
                    @Ativo, @SenhaHash, @GitLab, @Bitbucket, @Versao)
            """;
        CommandDefinition comando = new(sql, Parametros(conta), transacao, cancellationToken: token);
        return conexao.ExecuteAsync(comando);
    }

    public async Task AtualizarAsync(Conta conta, CancellationToken token)
    {
        const string sql = """
            UPDATE "Accounts"
               SET "Name" = @Nome, "Email" = @Email, "Role" = @Perfil,
                   "AllProjects" = @TodosProjetos, "ProjectIds" = @ProjetosIds,
                   "Active" = @Ativo, "PasswordHash" = @SenhaHash,
                   "GitLab" = @GitLab, "Bitbucket" = @Bitbucket, "Stamp" = gen_random_uuid()
             WHERE "Id" = @Id AND "Stamp" = @Versao
            RETURNING "Stamp"
            """;
        CommandDefinition comando = new(sql, Parametros(conta), cancellationToken: token);
        conta.Versao = await conexao.QuerySingleOrDefaultAsync<Guid?>(comando)
            ?? throw new DadosDesatualizadosException();
    }

    public async Task RegistrarLeituraAsync(Conta conta, CancellationToken token)
    {
        const string sql = """
            UPDATE "Accounts"
               SET "ReadThrough" = GREATEST("ReadThrough", @LeuAte)
             WHERE "Id" = @Id AND "Stamp" = @Versao
            """;
        CommandDefinition comando = new(sql, new { conta.Id, conta.Versao, conta.LeuAte }, cancellationToken: token);
        if (await conexao.ExecuteAsync(comando) == 0) throw new DadosDesatualizadosException();
    }

    private static object Parametros(Conta conta) => new
    {
        conta.Id, conta.Nome, conta.Email, Perfil = PerfilBanco.ParaTexto(conta.Perfil),
        conta.TodosProjetos, conta.ProjetosIds, conta.Ativo, conta.SenhaHash, conta.GitLab,
        conta.Bitbucket, conta.Versao
    };

    private sealed class LinhaConta
    {
        public required string Id { get; init; }
        public required string Nome { get; init; }
        public required string Email { get; init; }
        public required string Perfil { get; init; }
        public bool TodosProjetos { get; init; }
        public string[] ProjetosIds { get; init; } = [];
        public bool Ativo { get; init; }
        public string? SenhaHash { get; init; }
        public string? GitLab { get; init; }
        public string? Bitbucket { get; init; }
        public Guid Versao { get; init; }
        public DateTime? LeuAte { get; init; }

        public Conta ParaConta() => new()
        {
            Id = Id,
            Nome = Nome,
            Email = Email,
            Perfil = PerfilBanco.DoTexto(Perfil),
            TodosProjetos = TodosProjetos,
            ProjetosIds = ProjetosIds,
            Ativo = Ativo,
            SenhaHash = SenhaHash,
            GitLab = GitLab,
            Bitbucket = Bitbucket,
            Versao = Versao,
            LeuAte = LeuAte
        };
    }
}
