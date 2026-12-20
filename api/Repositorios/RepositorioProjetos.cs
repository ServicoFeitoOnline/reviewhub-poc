using System.Data;
using Dapper;
using Npgsql;
using ReviewHub.Dominio;
using ReviewHub.Repositorios.Interfaces;

namespace ReviewHub.Repositorios;

public sealed class RepositorioProjetos(NpgsqlConnection conexao) : IRepositorioProjetos
{
    private const string Colunas = """
        p."Id", p."Name" AS "Nome", p."Tech" AS "Tecnologia", p."Platform" AS "Plataforma",
        p."Repository" AS "Repositorio", p."Pipeline", p."LeadEmail" AS "EmailResponsavel",
        p."Local", p."Version" AS "Versao"
        """;

    public Task<Projeto?> ObterAsync(string id, CancellationToken token)
    {
        const string sql = $"""
            SELECT {Colunas}
              FROM "Projects" p
             WHERE p."Id" = @Id
            """;
        CommandDefinition comando = new(sql, new { Id = id }, cancellationToken: token);
        return conexao.QuerySingleOrDefaultAsync<Projeto>(comando);
    }

    public async Task<Projeto?> ObterComRegrasAsync(string id, CancellationToken token)
    {
        List<Projeto> projetos = await ConsultarComRegrasAsync(false, [id], token);
        return projetos.SingleOrDefault();
    }

    public Task<List<Projeto>> ListarComRegrasAsync(Conta conta, CancellationToken token) =>
        ConsultarComRegrasAsync(conta.TodosProjetos, conta.ProjetosIds, token);

    private async Task<List<Projeto>> ConsultarComRegrasAsync(
        bool todos, string[] projetosIds, CancellationToken token)
    {
        const string sql = $"""
            SELECT {Colunas},
                   r."ProjectId" AS "ProjetoId", r."Code" AS "Codigo",
                   r."Description" AS "Descricao", r."Enabled" AS "Ativa"
              FROM "Projects" p
              LEFT JOIN "ProjectRule" r ON r."ProjectId" = p."Id"
             WHERE @Todos OR p."Id" = ANY(@ProjetosIds)
             ORDER BY p."Name", p."Id", r."Code"
            """;
        CommandDefinition comando = new(sql, new { Todos = todos, ProjetosIds = projetosIds }, cancellationToken: token);

        Dictionary<string, Projeto> projetos = [];
        Projeto AdicionarRegra(Projeto projeto, RegraProjeto? regra)
        {
            if (!projetos.TryGetValue(projeto.Id, out Projeto? existente))
            {
                existente = projeto;
                projetos.Add(projeto.Id, existente);
            }
            if (regra is not null) existente.Regras.Add(regra);
            return existente;
        }

        await conexao.QueryAsync<Projeto, RegraProjeto?, Projeto>(comando, AdicionarRegra, splitOn: "ProjetoId");
        return projetos.Values.ToList();
    }

    public Task<int> ContarPorIdsAsync(List<string> ids, CancellationToken token)
    {
        const string sql = """
            SELECT count(*)::integer FROM "Projects" WHERE "Id" = ANY(@Ids)
            """;
        CommandDefinition comando = new(sql, new { Ids = ids.ToArray() }, cancellationToken: token);
        return conexao.QuerySingleAsync<int>(comando);
    }

    public Task<bool> ExisteRepositorioAsync(string plataforma, string repositorio, CancellationToken token)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM "Projects"
                 WHERE "Platform" = @Plataforma AND "Repository" = @Repositorio
            )
            """;
        CommandDefinition comando = new(sql, new { Plataforma = plataforma, Repositorio = repositorio },
            cancellationToken: token);
        return conexao.QuerySingleAsync<bool>(comando);
    }

    public async Task InserirAsync(Projeto projeto, CancellationToken token)
    {
        const string inserirProjeto = """
            INSERT INTO "Projects" ("Id", "Name", "Tech", "Platform", "Repository",
                                    "Pipeline", "LeadEmail", "Local", "Version")
            VALUES (@Id, @Nome, @Tecnologia, @Plataforma, @Repositorio,
                    @Pipeline, @EmailResponsavel, @Local, @Versao)
            """;
        const string inserirRegras = """
            INSERT INTO "ProjectRule" ("ProjectId", "Code", "Description", "Enabled")
            VALUES (@ProjetoId, @Codigo, @Descricao, @Ativa)
            """;

        await using NpgsqlTransaction transacao = await IniciarTransacaoAsync(token);
        await conexao.ExecuteAsync(new CommandDefinition(inserirProjeto, projeto, transacao, cancellationToken: token));
        await conexao.ExecuteAsync(new CommandDefinition(inserirRegras, projeto.Regras, transacao, cancellationToken: token));
        await transacao.CommitAsync(token);
    }

    public async Task AtualizarAsync(Projeto projeto, CancellationToken token)
    {
        const string sql = """
            UPDATE "Projects"
               SET "Name" = @Nome, "Tech" = @Tecnologia, "Pipeline" = @Pipeline,
                   "LeadEmail" = @EmailResponsavel, "Version" = gen_random_uuid()
             WHERE "Id" = @Id AND "Version" = @Versao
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
             WHERE "Id" = @Id AND "Version" = @Versao
            RETURNING "Version"
            """;
        const string atualizarRegra = """
            UPDATE "ProjectRule"
               SET "Description" = @Descricao, "Enabled" = @Ativa
             WHERE "ProjectId" = @ProjetoId AND "Code" = @Codigo
            """;

        await using NpgsqlTransaction transacao = await IniciarTransacaoAsync(token);
        CommandDefinition gravarVersao = new(atualizarVersao, projeto, transacao, cancellationToken: token);
        Guid novaVersao = await conexao.QuerySingleOrDefaultAsync<Guid?>(gravarVersao)
            ?? throw new DadosDesatualizadosException();

        CommandDefinition gravarRegra = new(atualizarRegra, regra, transacao, cancellationToken: token);
        if (await conexao.ExecuteAsync(gravarRegra) == 0) throw new DadosDesatualizadosException();

        await transacao.CommitAsync(token);
        projeto.Versao = novaVersao;
    }

    private async Task<NpgsqlTransaction> IniciarTransacaoAsync(CancellationToken token)
    {
        if (conexao.State == ConnectionState.Closed) await conexao.OpenAsync(token);
        return await conexao.BeginTransactionAsync(token);
    }
}
