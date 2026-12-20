using System.Data;
using System.Text.Json;
using Dapper;
using Npgsql;
using ReviewHub.Dominio;
using ReviewHub.Repositorios.Interfaces;

namespace ReviewHub.Repositorios;

public sealed class RepositorioPipelines(NpgsqlConnection conexao, IRepositorioEntregas entregas) : IRepositorioPipelines
{
    public async Task<RelatorioPipeline?> ObterAsync(string projetoId, int idExterno, string sha, CancellationToken token)
    {
        const string sql = """
            SELECT "Checks"::text AS "Verificacoes", "RelatedTests" AS "Testes",
                   "Run" AS "Execucao", "TestContextRun" AS "ExecucaoDosTestes"
              FROM "Reports"
             WHERE "ProjectId" = @ProjetoId AND "ExternalId" = @IdExterno AND "Sha" = @Sha
            """;
        CommandDefinition comando = new(sql, new { ProjetoId = projetoId, IdExterno = idExterno, Sha = sha },
            cancellationToken: token);
        LinhaRelatorio? linha = await conexao.QuerySingleOrDefaultAsync<LinhaRelatorio>(comando);
        if (linha is null) return null;

        return new RelatorioPipeline
        {
            ProjetoId = projetoId,
            IdExterno = idExterno,
            Sha = sha,
            Verificacoes = JsonSerializer.Deserialize<List<Verificacao>>(linha.Verificacoes)
                ?? throw new InvalidDataException("O relatório não contém verificações."),
            TestesRelacionados = [.. linha.Testes],
            Execucao = linha.Execucao,
            ExecucaoDosTestes = linha.ExecucaoDosTestes
        };
    }

    public async Task<bool> RegistrarSeMaisRecenteAsync(RelatorioPipeline relatorio, CancellationToken token)
    {
        // O PostgreSQL compara as versões na própria gravação. Uma execução atrasada
        // não sobrescreve a atual nem agenda outra sincronização.
        const string sql = """
            INSERT INTO "Reports" AS anterior
                ("ProjectId", "ExternalId", "Sha", "Run", "Checks", "RelatedTests", "TestContextRun")
            VALUES (@ProjetoId, @IdExterno, @Sha, @Execucao, @Verificacoes::jsonb, @Testes, @Execucao)
            ON CONFLICT ("ProjectId", "ExternalId", "Sha") DO UPDATE
               SET "Run" = EXCLUDED."Run",
                   "Checks" = EXCLUDED."Checks",
                   "RelatedTests" = EXCLUDED."RelatedTests",
                   "TestContextRun" = CASE WHEN anterior."RelatedTests" = EXCLUDED."RelatedTests"
                                           THEN anterior."TestContextRun" ELSE EXCLUDED."Run" END
             WHERE anterior."Run" < EXCLUDED."Run"
            """;

        if (conexao.State != ConnectionState.Open) await conexao.OpenAsync(token);
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync(token);
        CommandDefinition comando = new(sql, new
        {
            relatorio.ProjetoId, relatorio.IdExterno, relatorio.Sha, relatorio.Execucao,
            Verificacoes = JsonSerializer.Serialize(relatorio.Verificacoes),
            Testes = relatorio.TestesRelacionados.ToArray()
        }, transacao, cancellationToken: token);

        if (await conexao.ExecuteAsync(comando) == 0) return false;

        Entrega sincronizacao = Entrega.Sincronizar(relatorio.ProjetoId, relatorio.IdExterno);
        await entregas.InserirAsync(sincronizacao, token, transacao);
        await transacao.CommitAsync(token);
        return true;
    }

    private sealed class LinhaRelatorio
    {
        public required string Verificacoes { get; init; }
        public string[] Testes { get; init; } = [];
        public long Execucao { get; init; }
        public long ExecucaoDosTestes { get; init; }
    }
}
