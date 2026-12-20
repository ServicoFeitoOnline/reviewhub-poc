using System.Data;
using System.Text.Json;
using Dapper;
using Npgsql;
using ReviewHub.Dominio;
using ReviewHub.Repositorios.Interfaces;

namespace ReviewHub.Repositorios;

public sealed class RepositorioRevisoes(NpgsqlConnection conexao) : IRepositorioRevisoes
{
    private const string Consulta = """
        SELECT "Value"::text AS "Conteudo", "Version" AS "Versao", "AppliedRun" AS "ExecucaoAplicada"
        FROM "Reviews"
        """;

    public Task<RegistroRevisao?> ObterAsync(int id, CancellationToken token) =>
        ConsultarAsync(Consulta + """ WHERE "Id" = @Id""", new { Id = id }, token);

    public Task<RegistroRevisao?> ObterPorIdExternoAsync(string projetoId, int idExterno, CancellationToken token) =>
        ConsultarAsync(Consulta + """ WHERE "ProjectId" = @ProjetoId AND "ExternalId" = @IdExterno""",
            new { ProjetoId = projetoId, IdExterno = idExterno }, token);

    private async Task<RegistroRevisao?> ConsultarAsync(string sql, object parametros, CancellationToken token)
    {
        CommandDefinition comando = new(sql, parametros, cancellationToken: token);
        LinhaRevisao? linha = await conexao.QuerySingleOrDefaultAsync<LinhaRevisao>(comando);
        return linha?.ParaRegistro();
    }

    public async Task<List<RegistroRevisao>> ListarAsync(string[] projetosIds, string? autorId, CancellationToken token)
    {
        const string sql = Consulta + """

            WHERE "ProjectId" = ANY(@ProjetosIds)
              AND (@AutorId::text IS NULL OR "AuthorId" = @AutorId)
            """;
        CommandDefinition comando = new(sql, new { ProjetosIds = projetosIds, AutorId = autorId }, cancellationToken: token);
        IEnumerable<LinhaRevisao> linhas = await conexao.QueryAsync<LinhaRevisao>(comando);
        return linhas.Select(linha => linha.ParaRegistro()).ToList();
    }

    public Task<int> ProximoIdAsync(CancellationToken token) =>
        conexao.QuerySingleAsync<int>(new CommandDefinition(
            "SELECT nextval('review_ids')::integer", cancellationToken: token));

    public async Task SalvarAsync(RegistroRevisao registro, CancellationToken token, IDbTransaction? transacao = null)
    {
        const string inserir = """
            INSERT INTO "Reviews" ("Id", "ProjectId", "AuthorId", "ExternalId", "Version", "AppliedRun", "Value")
            VALUES (@Id, @ProjetoId, @AutorId, @IdExterno, @Versao, @ExecucaoAplicada, @Conteudo::jsonb)
            """;
        const string atualizar = """
            UPDATE "Reviews"
            SET "Version" = @Versao, "AppliedRun" = @ExecucaoAplicada, "Value" = @Conteudo::jsonb
            WHERE "Id" = @Id AND "Version" = @VersaoAnterior
            """;
        string sql = registro.Versao == RegistroRevisao.VersaoInicial ? inserir : atualizar;
        Revisao revisao = registro.Revisao;
        CommandDefinition comando = new(sql, new
        {
            revisao.Id, revisao.ProjetoId, revisao.AutorId, revisao.IdExterno, registro.Versao,
            registro.ExecucaoAplicada, VersaoAnterior = registro.Versao - 1,
            Conteudo = JsonSerializer.Serialize(revisao)
        }, transacao, cancellationToken: token);

        if (await conexao.ExecuteAsync(comando) != 1) throw new DadosDesatualizadosException();
    }

    private sealed record LinhaRevisao(string Conteudo, int Versao, long? ExecucaoAplicada)
    {
        public RegistroRevisao ParaRegistro()
        {
            Revisao revisao = JsonSerializer.Deserialize<Revisao>(Conteudo)
                ?? throw new InvalidDataException("O conteúdo da revisão está vazio.");
            return new RegistroRevisao(revisao, Versao) { ExecucaoAplicada = ExecucaoAplicada };
        }
    }
}
