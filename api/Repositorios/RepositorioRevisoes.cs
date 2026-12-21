using System.Data;
using System.Text.Json;
using Dapper;
using Npgsql;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;

namespace ReviewHub.Repositorios;

public sealed class RepositorioRevisoes(NpgsqlConnection conexao) : IRepositorioRevisoes
{
    public async Task<RegistroRevisao?> ObterAsync(int id, CancellationToken token)
    {
        const string sql = """
            SELECT "Value"::text AS "Conteudo",
                   "Version" AS "Versao",
                   "AppliedRun" AS "ExecucaoAplicada"
              FROM "Reviews"
             WHERE "Id" = @Id
            """;

        CommandDefinition comando = new(sql, new { Id = id }, cancellationToken: token);
        RevisaoBancoDTO? revisao = await conexao.QuerySingleOrDefaultAsync<RevisaoBancoDTO>(comando);
        return revisao is null ? null : MapearRegistro(revisao);
    }

    public async Task<RegistroRevisao?> ObterPorIdExternoAsync(
        string projetoId, int idExterno, CancellationToken token)
    {
        const string sql = """
            SELECT "Value"::text AS "Conteudo",
                   "Version" AS "Versao",
                   "AppliedRun" AS "ExecucaoAplicada"
              FROM "Reviews"
             WHERE "ProjectId" = @ProjetoId
               AND "ExternalId" = @IdExterno
            """;

        CommandDefinition comando = new(sql, new
        {
            ProjetoId = projetoId,
            IdExterno = idExterno
        }, cancellationToken: token);

        RevisaoBancoDTO? revisao = await conexao.QuerySingleOrDefaultAsync<RevisaoBancoDTO>(comando);
        return revisao is null ? null : MapearRegistro(revisao);
    }

    public async Task<List<RegistroRevisao>> ListarAsync(
        string[] projetosDaEquipe,
        string[] projetosDoAutor,
        string autorId,
        CancellationToken token)
    {
        const string sql = """
            SELECT "Value"::text AS "Conteudo",
                   "Version" AS "Versao",
                   "AppliedRun" AS "ExecucaoAplicada"
              FROM "Reviews"
             WHERE "ProjectId" = ANY(@ProjetosDaEquipe)
                OR ("ProjectId" = ANY(@ProjetosDoAutor) AND "AuthorId" = @AutorId)
            """;

        CommandDefinition comando = new(sql, new
        {
            ProjetosDaEquipe = projetosDaEquipe,
            ProjetosDoAutor = projetosDoAutor,
            AutorId = autorId
        }, cancellationToken: token);

        IEnumerable<RevisaoBancoDTO> revisoes = await conexao.QueryAsync<RevisaoBancoDTO>(comando);
        return revisoes.Select(MapearRegistro).ToList();
    }

    public Task<int> ProximoIdAsync(CancellationToken token)
    {
        const string sql = "SELECT nextval('review_ids')::integer";

        CommandDefinition comando = new(sql, cancellationToken: token);
        return conexao.QuerySingleAsync<int>(comando);
    }

    public Task SalvarAsync(RegistroRevisao registro, CancellationToken token, IDbTransaction? transacao = null)
    {
        return registro.Versao == RegistroRevisao.VersaoInicial
            ? InserirAsync(registro, token, transacao)
            : AtualizarAsync(registro, token, transacao);
    }

    private async Task InserirAsync(RegistroRevisao registro, CancellationToken token, IDbTransaction? transacao)
    {
        const string sql = """
            INSERT INTO "Reviews" ("Id", "ProjectId", "AuthorId", "ExternalId", "Version", "AppliedRun", "Value")
            VALUES (@Id, @ProjetoId, @AutorId, @IdExterno, @Versao, @ExecucaoAplicada, @Conteudo::jsonb)
            """;

        CommandDefinition comando = new(sql, new
        {
            registro.Revisao.Id,
            registro.Revisao.ProjetoId,
            registro.Revisao.AutorId,
            registro.Revisao.IdExterno,
            registro.Versao,
            registro.ExecucaoAplicada,
            Conteudo = JsonSerializer.Serialize(registro.Revisao)
        }, transacao, cancellationToken: token);

        if (await conexao.ExecuteAsync(comando) != 1)
        {
            throw new DadosDesatualizadosException();
        }
    }

    private async Task AtualizarAsync(RegistroRevisao registro, CancellationToken token, IDbTransaction? transacao)
    {
        const string sql = """
            UPDATE "Reviews"
               SET "Version" = @Versao,
                   "AppliedRun" = @ExecucaoAplicada,
                   "Value" = @Conteudo::jsonb
             WHERE "Id" = @Id
               AND "Version" = @VersaoAnterior
            """;

        CommandDefinition comando = new(sql, new
        {
            registro.Revisao.Id,
            registro.Versao,
            registro.ExecucaoAplicada,
            VersaoAnterior = registro.Versao - 1,
            Conteudo = JsonSerializer.Serialize(registro.Revisao)
        }, transacao, cancellationToken: token);

        if (await conexao.ExecuteAsync(comando) != 1)
        {
            throw new DadosDesatualizadosException();
        }
    }

    private static RegistroRevisao MapearRegistro(RevisaoBancoDTO dados)
    {
        Revisao revisao = JsonSerializer.Deserialize<Revisao>(dados.Conteudo)
            ?? throw new InvalidDataException("O conteúdo da revisão está vazio.");

        return new RegistroRevisao(revisao, dados.Versao) { ExecucaoAplicada = dados.ExecucaoAplicada };
    }
}
