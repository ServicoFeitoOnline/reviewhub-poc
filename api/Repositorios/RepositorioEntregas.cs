using System.Data;
using Dapper;
using Npgsql;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;

namespace ReviewHub.Repositorios;

public sealed class RepositorioEntregas(
    NpgsqlConnection conexao,
    IRepositorioRevisoes revisoes) : IRepositorioEntregas
{
    public async Task<Entrega?> ObterAsync(long id, CancellationToken token)
    {
        const string sql = """
            SELECT "Id",
                   "Kind" AS "Tipo",
                   "ProjectId" AS "ProjetoId",
                   "ReviewId" AS "RevisaoId",
                   "ExternalId" AS "IdExterno",
                   "Sha",
                   "Recipient" AS "Destinatario",
                   "Body" AS "Mensagem",
                   "State" AS "Estado",
                   "Attempts" AS "Tentativas",
                   "Error" AS "Erro",
                   "CreatedUtc" AS "CriadaEmUtc",
                   "DueUtc" AS "AgendadaParaUtc",
                   "Version" AS "Versao"
              FROM "Deliveries"
             WHERE "Id" = @Id
            """;

        CommandDefinition comando = new(sql, new { Id = id }, cancellationToken: token);
        EntregaBancoDTO? entrega = await conexao.QuerySingleOrDefaultAsync<EntregaBancoDTO>(comando);
        return entrega is null ? null : MapearEntrega(entrega);
    }

    public async Task<Entrega?> ObterProximaAsync(DateTime agoraUtc, CancellationToken token)
    {
        const string sql = """
            SELECT "Id",
                   "Kind" AS "Tipo",
                   "ProjectId" AS "ProjetoId",
                   "ReviewId" AS "RevisaoId",
                   "ExternalId" AS "IdExterno",
                   "Sha",
                   "Recipient" AS "Destinatario",
                   "Body" AS "Mensagem",
                   "State" AS "Estado",
                   "Attempts" AS "Tentativas",
                   "Error" AS "Erro",
                   "CreatedUtc" AS "CriadaEmUtc",
                   "DueUtc" AS "AgendadaParaUtc",
                   "Version" AS "Versao"
              FROM "Deliveries"
             WHERE "State" = @Aguardando
               AND "DueUtc" <= @AgoraUtc
             ORDER BY "DueUtc", "Id"
             LIMIT 1
            """;

        CommandDefinition comando = new(sql, new
        {
            Aguardando = Estados[EstadoEntrega.Aguardando],
            AgoraUtc = agoraUtc
        }, cancellationToken: token);

        EntregaBancoDTO? entrega = await conexao.QuerySingleOrDefaultAsync<EntregaBancoDTO>(comando);
        return entrega is null ? null : MapearEntrega(entrega);
    }

    public async Task<List<Entrega>> ListarRecentesAsync(string[] projetosIds, int limite, CancellationToken token)
    {
        const string sql = """
            SELECT "Id",
                   "Kind" AS "Tipo",
                   "ProjectId" AS "ProjetoId",
                   "ReviewId" AS "RevisaoId",
                   "ExternalId" AS "IdExterno",
                   "Sha",
                   "Recipient" AS "Destinatario",
                   "Body" AS "Mensagem",
                   "State" AS "Estado",
                   "Attempts" AS "Tentativas",
                   "Error" AS "Erro",
                   "CreatedUtc" AS "CriadaEmUtc",
                   "DueUtc" AS "AgendadaParaUtc",
                   "Version" AS "Versao"
              FROM "Deliveries"
             WHERE "ProjectId" = ANY(@ProjetosIds)
             ORDER BY ("State" = @Falhou) DESC, "Id" DESC
             LIMIT @Limite
            """;

        CommandDefinition comando = new(sql, new
        {
            ProjetosIds = projetosIds,
            Falhou = Estados[EstadoEntrega.Falhou],
            Limite = limite
        }, cancellationToken: token);

        IEnumerable<EntregaBancoDTO> entregas = await conexao.QueryAsync<EntregaBancoDTO>(comando);
        return entregas.Select(MapearEntrega).ToList();
    }

    public Task InserirAsync(Entrega entrega, CancellationToken token, IDbTransaction? transacao = null)
    {
        const string sql = """
            INSERT INTO "Deliveries" ("Kind", "ProjectId", "ReviewId", "ExternalId", "Sha", "Recipient", "Body",
                                      "State", "Attempts", "Error", "CreatedUtc", "DueUtc", "Version")
            VALUES (@Tipo, @ProjetoId, @RevisaoId, @IdExterno, @Sha, @Destinatario, @Mensagem,
                    @Estado, @Tentativas, @Erro, @CriadaEmUtc, @AgendadaParaUtc, @Versao)
            """;

        CommandDefinition comando = new(sql, new
        {
            Tipo = Tipos[entrega.Tipo],
            entrega.ProjetoId,
            entrega.RevisaoId,
            entrega.IdExterno,
            entrega.Sha,
            entrega.Destinatario,
            entrega.Mensagem,
            Estado = Estados[entrega.Estado],
            entrega.Tentativas,
            entrega.Erro,
            entrega.CriadaEmUtc,
            entrega.AgendadaParaUtc,
            entrega.Versao
        }, transacao, cancellationToken: token);

        return conexao.ExecuteAsync(comando);
    }

    public async Task AtualizarAsync(Entrega entrega, CancellationToken token, IDbTransaction? transacao = null)
    {
        const string sql = """
            UPDATE "Deliveries"
               SET "State" = @Estado,
                   "Attempts" = @Tentativas,
                   "Error" = @Erro,
                   "DueUtc" = @AgendadaParaUtc,
                   "Version" = gen_random_uuid()
             WHERE "Id" = @Id
               AND "Version" = @Versao
            RETURNING "Version"
            """;

        CommandDefinition comando = new(sql, new
        {
            entrega.Id,
            Estado = Estados[entrega.Estado],
            entrega.Tentativas,
            entrega.Erro,
            entrega.AgendadaParaUtc,
            entrega.Versao
        }, transacao, cancellationToken: token);

        entrega.Versao = await conexao.QuerySingleOrDefaultAsync<Guid?>(comando)
            ?? throw new DadosDesatualizadosException();
    }

    public Task SalvarComRevisaoAsync(
        RegistroRevisao registro, IReadOnlyList<Entrega> novas, CancellationToken token) =>
        SalvarEmTransacaoAsync(registro, novas, null, token);

    public Task SalvarResultadoAsync(Entrega entrega, ResultadoEntregaDTO resultado, CancellationToken token) =>
        resultado.Registro is null && resultado.Proximas.Count == 0
            ? AtualizarAsync(entrega, token)
            : SalvarEmTransacaoAsync(resultado.Registro, resultado.Proximas, entrega, token);

    // A integração já terminou. Só a gravação da revisão e das entregas ocupa a transação.
    private async Task SalvarEmTransacaoAsync(
        RegistroRevisao? registro, IReadOnlyList<Entrega> novas, Entrega? processada, CancellationToken token)
    {
        if (conexao.State != ConnectionState.Open)
        {
            await conexao.OpenAsync(token);
        }

        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync(token);

        if (registro is not null)
        {
            await revisoes.SalvarAsync(registro, token, transacao);
        }

        if (processada is not null)
        {
            await AtualizarAsync(processada, token, transacao);
        }

        foreach (Entrega nova in novas)
        {
            await InserirAsync(nova, token, transacao);
        }

        await transacao.CommitAsync(token);
    }

    private static Entrega MapearEntrega(EntregaBancoDTO entrega) => new()
    {
        Id = entrega.Id,
        Tipo = Tipos.Single(par => par.Value == entrega.Tipo).Key,
        ProjetoId = entrega.ProjetoId,
        RevisaoId = entrega.RevisaoId,
        IdExterno = entrega.IdExterno,
        Sha = entrega.Sha,
        Destinatario = entrega.Destinatario,
        Mensagem = entrega.Mensagem,
        Estado = Estados.Single(par => par.Value == entrega.Estado).Key,
        Tentativas = entrega.Tentativas,
        Erro = entrega.Erro,
        CriadaEmUtc = entrega.CriadaEmUtc,
        AgendadaParaUtc = entrega.AgendadaParaUtc,
        Versao = entrega.Versao
    };

    // Os valores persistidos em bancos existentes e os nomes da API são independentes.
    private static readonly Dictionary<TipoEntrega, string> Tipos = new()
    {
        [TipoEntrega.Sincronizacao] = "Sync",
        [TipoEntrega.Analise] = "Analyze",
        [TipoEntrega.Status] = "Status",
        [TipoEntrega.Email] = "Email"
    };

    private static readonly Dictionary<EstadoEntrega, string> Estados = new()
    {
        [EstadoEntrega.Aguardando] = "Waiting",
        [EstadoEntrega.Concluida] = "Delivered",
        [EstadoEntrega.Falhou] = "Failed",
        [EstadoEntrega.Local] = "Local",
        [EstadoEntrega.Substituida] = "Superseded"
    };
}
