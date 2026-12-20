using System.Reflection;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using ReviewHub.Dados.CargaInicial;
using ReviewHub.Dominio;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Validacoes;

namespace ReviewHub.Dados;

public static class InicializacaoBanco
{
    private const string PrefixoMigracoes = "ReviewHub.Dados.Migracoes.";
    private const string RecursoCargaLocal = "ReviewHub.Dados.CargaInicial.local.sql";
    private static readonly Assembly AssemblyDaApi = typeof(InicializacaoBanco).Assembly;

    public static async Task InicializarBancoAsync(this WebApplication aplicacao, ModoExecucao modo)
    {
        await using AsyncServiceScope escopo = aplicacao.Services.CreateAsyncScope();
        NpgsqlConnection conexao = escopo.ServiceProvider.GetRequiredService<NpgsqlConnection>();
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();

        // O PostgreSQL libera a trava ao concluir a transação, inclusive em caso de falha.
        await conexao.ExecuteAsync("SELECT pg_advisory_xact_lock(hashtext('reviewhub.bootstrap'))",
            transaction: transacao);
        await AplicarMigracoesAsync(conexao, transacao);

        if (await PrecisaCargaInicialAsync(conexao, transacao, modo))
        {
            if (modo.Local)
            {
                string sql = await LerScriptAsync(RecursoCargaLocal);
                await CargaLocal.InserirAsync(conexao, transacao, sql);
            }
            else
            {
                IPasswordHasher<Conta> gerador = escopo.ServiceProvider.GetRequiredService<IPasswordHasher<Conta>>();
                IRepositorioContas contas = escopo.ServiceProvider.GetRequiredService<IRepositorioContas>();
                await CriarAdministradorAsync(contas, transacao, aplicacao.Configuration, gerador);
            }
        }

        await transacao.CommitAsync();
    }

    private static async Task AplicarMigracoesAsync(NpgsqlConnection conexao, NpgsqlTransaction transacao)
    {
        const string criarHistorico = """
            CREATE TABLE IF NOT EXISTS reviewhub_migracoes (
                arquivo text PRIMARY KEY,
                aplicada_em timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
            )
            """;
        await conexao.ExecuteAsync(criarHistorico, transaction: transacao);

        string[] scripts = AssemblyDaApi.GetManifestResourceNames()
            .Where(nome => nome.StartsWith(PrefixoMigracoes, StringComparison.Ordinal) &&
                nome.EndsWith(".sql", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (scripts.Length == 0)
            throw new InvalidOperationException("Os scripts de migração não foram incluídos na API.");

        IEnumerable<string> historico = await conexao.QueryAsync<string>(
            "SELECT arquivo FROM reviewhub_migracoes", transaction: transacao);
        HashSet<string> aplicadas = historico.ToHashSet(StringComparer.Ordinal);

        foreach (string recurso in scripts)
        {
            string arquivo = recurso[PrefixoMigracoes.Length..];
            if (aplicadas.Contains(arquivo)) continue;

            string sql = await LerScriptAsync(recurso);
            await conexao.ExecuteAsync(sql, transaction: transacao);
            await conexao.ExecuteAsync("INSERT INTO reviewhub_migracoes (arquivo) VALUES (@arquivo)",
                new { arquivo }, transacao);
        }
    }

    private static async Task<string> LerScriptAsync(string recurso)
    {
        using Stream arquivo = AssemblyDaApi.GetManifestResourceStream(recurso)
            ?? throw new InvalidOperationException($"Script SQL ausente na API: {recurso}.");
        using StreamReader leitor = new(arquivo);
        return await leitor.ReadToEndAsync();
    }

    private static async Task<bool> PrecisaCargaInicialAsync(
        NpgsqlConnection conexao, NpgsqlTransaction transacao, ModoExecucao modo)
    {
        const string consultarContas = """
            SELECT EXISTS (SELECT 1 FROM "Accounts"),
                   EXISTS (SELECT 1 FROM "Accounts" WHERE "PasswordHash" IS NULL)
            """;
        (bool possuiContas, bool possuiContasLocais) =
            await conexao.QuerySingleAsync<(bool, bool)>(consultarContas, transaction: transacao);
        if (possuiContas)
        {
            if (modo.Local != possuiContasLocais)
                throw new InvalidOperationException("O banco selecionado pertence a outro ambiente.");
            return false;
        }

        const string consultarDados = """
            SELECT EXISTS (SELECT 1 FROM "Projects")
                OR EXISTS (SELECT 1 FROM "Reports")
                OR EXISTS (SELECT 1 FROM "Deliveries")
            """;
        if (await conexao.QuerySingleAsync<bool>(consultarDados, transaction: transacao))
            throw new InvalidOperationException(
                "O banco já possui dados sem contas. Verifique a conexão antes da carga inicial.");

        return true;
    }

    private static async Task CriarAdministradorAsync(IRepositorioContas contas, NpgsqlTransaction transacao,
        IConfiguration configuracao, IPasswordHasher<Conta> gerador)
    {
        Conta administrador = new()
        {
            Id = "admin",
            Nome = "Administrador",
            Email = Validacao.Email(configuracao["Bootstrap:Email"]),
            Perfil = Perfil.Administrador,
            TodosProjetos = true
        };
        string senha = Validacao.Senha(configuracao["Bootstrap:Password"]);
        administrador.SenhaHash = gerador.HashPassword(administrador, senha);

        await contas.InserirAsync(administrador, CancellationToken.None, transacao);
    }
}
