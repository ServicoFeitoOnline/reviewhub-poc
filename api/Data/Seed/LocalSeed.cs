using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using ReviewHub.Domain;

namespace ReviewHub.Data.Seed;

internal static class LocalSeed
{
    private const string ResourceName = "ReviewHub.Data.Seed.local.sql";

    internal static async Task InsertAsync(ReviewDb db)
    {
        using Stream stream = typeof(LocalSeed).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Script de carga local ausente na API.");
        using StreamReader reader = new(stream);
        string sql = await reader.ReadToEndAsync();

        // O catálogo e o fluxo de revisão são os mesmos usados pela API. As datas partem do primeiro acesso.
        IEnumerable<ReviewRecord> reviews = LocalReviews.Seed(DateTimeOffset.UtcNow)
            .Select(review => new ReviewRecord(review));
        await db.Database.ExecuteSqlRawAsync(sql,
            JsonParameter("rules", RuleCatalog.Definitions),
            JsonParameter("reviews", reviews));
    }

    private static NpgsqlParameter JsonParameter<T>(string name, T value) =>
        new(name, NpgsqlDbType.Jsonb) { Value = JsonSerializer.Serialize(value) };
}
