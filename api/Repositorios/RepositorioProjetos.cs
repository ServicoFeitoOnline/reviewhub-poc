using System.Data;
using Dapper;
using Npgsql;
using ReviewHub.Dominio;
using ReviewHub.Repositorios.Interfaces;

namespace ReviewHub.Repositorios;

public sealed class RepositorioProjetos(NpgsqlConnection conexao) : IRepositorioProjetos
{
    public Task<Projeto?> ObterAsync(string id, CancellationToken token)
    {
        const string sql = """
            SELECT p."Id",
                   p."Name" AS "Nome",
                   p."Tech" AS "Tecnologia",
                   p."Platform" AS "Plataforma",
                   p."Repository" AS "Repositorio",
                   p."Pipeline",
                   p."LeadEmail" AS "EmailResponsavel",
                   p."Local",
                   p."Monitoring" AS "MonitoramentoAtivo",
                   p."CommentOnGitLab" AS "ComentarNoGitLab",
                   p."ApproveOnGitLab" AS "AprovarNoGitLab",
                   p."Version" AS "Versao"
              FROM "Projects" p
             WHERE p."Id" = @Id
            """;

        CommandDefinition comando = new(sql, new { Id = id }, cancellationToken: token);
        return conexao.QuerySingleOrDefaultAsync<Projeto>(comando);
    }

    public async Task<Projeto?> ObterComRegrasAsync(string id, CancellationToken token)
    {
        const string sql = """
            SELECT p."Id",
                   p."Name" AS "Nome",
                   p."Tech" AS "Tecnologia",
                   p."Platform" AS "Plataforma",
                   p."Repository" AS "Repositorio",
                   p."Pipeline",
                   p."LeadEmail" AS "EmailResponsavel",
                   p."Local",
                   p."Monitoring" AS "MonitoramentoAtivo",
                   p."CommentOnGitLab" AS "ComentarNoGitLab",
                   p."ApproveOnGitLab" AS "AprovarNoGitLab",
                   p."Version" AS "Versao",
                   r."ProjectId" AS "ProjetoId",
                   r."Code" AS "Codigo",
                   r."Description" AS "Descricao",
                   r."Enabled" AS "Ativa"
              FROM "Projects" p
              LEFT JOIN "ProjectRule" r ON r."ProjectId" = p."Id"
             WHERE p."Id" = @Id
             ORDER BY r."Code"
            """;

        Projeto? encontrado = null;

        Projeto AdicionarRegra(Projeto projeto, RegraProjeto? regra)
        {
            encontrado ??= projeto;

            if (regra is not null)
            {
                encontrado.Regras.Add(regra);
            }

            return encontrado;
        }

        CommandDefinition comando = new(sql, new { Id = id }, cancellationToken: token);
        await conexao.QueryAsync<Projeto, RegraProjeto?, Projeto>(comando, AdicionarRegra, splitOn: "ProjetoId");
        return encontrado;
    }

    public async Task<List<Projeto>> ListarComRegrasAsync(
        bool todos, string[] projetosIds, CancellationToken token)
    {
        const string sql = """
            SELECT p."Id",
                   p."Name" AS "Nome",
                   p."Tech" AS "Tecnologia",
                   p."Platform" AS "Plataforma",
                   p."Repository" AS "Repositorio",
                   p."Pipeline",
                   p."LeadEmail" AS "EmailResponsavel",
                   p."Local",
                   p."Monitoring" AS "MonitoramentoAtivo",
                   p."CommentOnGitLab" AS "ComentarNoGitLab",
                   p."ApproveOnGitLab" AS "AprovarNoGitLab",
                   p."Version" AS "Versao",
                   r."ProjectId" AS "ProjetoId",
                   r."Code" AS "Codigo",
                   r."Description" AS "Descricao",
                   r."Enabled" AS "Ativa"
              FROM "Projects" p
              LEFT JOIN "ProjectRule" r ON r."ProjectId" = p."Id"
             WHERE @Todos OR p."Id" = ANY(@ProjetosIds)
             ORDER BY p."Name", p."Id", r."Code"
            """;

        Dictionary<string, Projeto> projetos = [];

        Projeto AdicionarRegra(Projeto projeto, RegraProjeto? regra)
        {
            if (!projetos.TryGetValue(projeto.Id, out Projeto? existente))
            {
                existente = projeto;
                projetos.Add(projeto.Id, existente);
            }

            if (regra is not null)
            {
                existente.Regras.Add(regra);
            }

            return existente;
        }

        CommandDefinition comando = new(sql, new
        {
            Todos = todos,
            ProjetosIds = projetosIds
        }, cancellationToken: token);

        await conexao.QueryAsync<Projeto, RegraProjeto?, Projeto>(comando, AdicionarRegra, splitOn: "ProjetoId");
        return projetos.Values.ToList();
    }

    public Task<int> ContarPorIdsAsync(List<string> ids, CancellationToken token)
    {
        const string sql = """
            SELECT count(*)::integer
              FROM "Projects"
             WHERE "Id" = ANY(@Ids)
            """;

        CommandDefinition comando = new(sql, new { Ids = ids.ToArray() }, cancellationToken: token);
        return conexao.QuerySingleAsync<int>(comando);
    }

    public Task<bool> ExisteRepositorioAsync(string plataforma, string repositorio, CancellationToken token)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM "Projects"
                 WHERE NOT "Local"
                   AND "Platform" = @Plataforma
                   AND lower("Repository") = lower(@Repositorio)
            )
            """;

        CommandDefinition comando = new(sql, new
        {
            Plataforma = plataforma,
            Repositorio = repositorio
        }, cancellationToken: token);

        return conexao.QuerySingleAsync<bool>(comando);
    }

    public async Task InserirAsync(Projeto projeto, CancellationToken token)
    {
        const string inserirProjeto = """
            INSERT INTO "Projects" ("Id", "Name", "Tech", "Platform", "Repository",
                                    "Pipeline", "LeadEmail", "Local", "Version",
                                    "Monitoring", "CommentOnGitLab", "ApproveOnGitLab")
            VALUES (@Id, @Nome, @Tecnologia, @Plataforma, @Repositorio,
                    @Pipeline, @EmailResponsavel, @Local, @Versao,
                    @MonitoramentoAtivo, @ComentarNoGitLab, @AprovarNoGitLab)
            """;

        const string inserirRegras = """
            INSERT INTO "ProjectRule" ("ProjectId", "Code", "Description", "Enabled")
            VALUES (@ProjetoId, @Codigo, @Descricao, @Ativa)
            """;

        await using NpgsqlTransaction transacao = await IniciarTransacaoAsync(token);
        CommandDefinition gravarProjeto = new(inserirProjeto, projeto, transacao, cancellationToken: token);
        CommandDefinition gravarRegras = new(inserirRegras, projeto.Regras, transacao, cancellationToken: token);

        await conexao.ExecuteAsync(gravarProjeto);
        await conexao.ExecuteAsync(gravarRegras);
        await transacao.CommitAsync(token);
    }

    public async Task AtualizarAsync(Projeto projeto, CancellationToken token)
    {
        const string sql = """
            UPDATE "Projects"
               SET "Name" = @Nome,
                   "Tech" = @Tecnologia,
                   "Platform" = @Plataforma,
                   "Repository" = @Repositorio,
                   "Monitoring" = @MonitoramentoAtivo,
                   "CommentOnGitLab" = @ComentarNoGitLab,
                   "ApproveOnGitLab" = @AprovarNoGitLab,
                   "Pipeline" = @Pipeline,
                   "LeadEmail" = @EmailResponsavel,
                   "Version" = gen_random_uuid()
             WHERE "Id" = @Id
               AND "Version" = @Versao
            RETURNING "Version"
            """;

        CommandDefinition comando = new(sql, projeto, cancellationToken: token);
        projeto.Versao = await conexao.QuerySingleOrDefaultAsync<Guid?>(comando)
            ?? throw new DadosDesatualizadosException();
    }

    public async Task AtualizarRegraAsync(Projeto projeto, RegraProjeto regra, CancellationToken token)
    {
        const string atualizarVersao = """
            UPDATE "Projects"
               SET "Version" = gen_random_uuid()
             WHERE "Id" = @Id
               AND "Version" = @Versao
            RETURNING "Version"
            """;

        const string atualizarRegra = """
            UPDATE "ProjectRule"
               SET "Description" = @Descricao,
                   "Enabled" = @Ativa
             WHERE "ProjectId" = @ProjetoId
               AND "Code" = @Codigo
            """;

        await using NpgsqlTransaction transacao = await IniciarTransacaoAsync(token);
        CommandDefinition gravarVersao = new(atualizarVersao, projeto, transacao, cancellationToken: token);
        Guid novaVersao = await conexao.QuerySingleOrDefaultAsync<Guid?>(gravarVersao)
            ?? throw new DadosDesatualizadosException();

        CommandDefinition gravarRegra = new(atualizarRegra, regra, transacao, cancellationToken: token);
        if (await conexao.ExecuteAsync(gravarRegra) == 0)
        {
            throw new DadosDesatualizadosException();
        }

        await transacao.CommitAsync(token);
        projeto.Versao = novaVersao;
    }

    private async Task<NpgsqlTransaction> IniciarTransacaoAsync(CancellationToken token)
    {
        if (conexao.State == ConnectionState.Closed)
        {
            await conexao.OpenAsync(token);
        }

        return await conexao.BeginTransactionAsync(token);
    }
}
