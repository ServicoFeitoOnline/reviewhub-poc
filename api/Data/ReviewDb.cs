using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using ReviewHub.Domain;

namespace ReviewHub.Data;

public sealed class ReviewDb(DbContextOptions<ReviewDb> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ReviewRecord> Reviews => Set<ReviewRecord>();
    public DbSet<DeliveryJob> Deliveries => Set<DeliveryJob>();
    public DbSet<PipelineReport> Reports => Set<PipelineReport>();

    // A revisão precisa de um ID antes de montar o histórico e agendar as entregas.
    public Task<int> NextReviewId(CancellationToken token) =>
        Database.SqlQueryRaw<int>("SELECT nextval('review_ids')::integer AS \"Value\"").SingleAsync(token);

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasSequence<int>("review_ids");
        model.Entity<Account>(account =>
        {
            account.HasIndex(a => a.Email).IsUnique();
            account.HasIndex(a => a.GitLab).IsUnique();
            account.HasIndex(a => a.Bitbucket).IsUnique();
            account.Property(a => a.Stamp).IsConcurrencyToken();
            account.Property(a => a.Role).HasConversion<string>();
            account.Ignore(a => a.Actor);
        });
        model.Entity<Project>(project =>
        {
            project.HasIndex(p => new { p.Platform, p.Repository }).IsUnique();
            project.Property(p => p.Version).IsConcurrencyToken();
            project.Ignore(p => p.Target);
            project.HasMany(p => p.Rules).WithOne().HasForeignKey(r => r.ProjectId);
        });
        model.Entity<ProjectRule>().HasKey(r => new { r.ProjectId, r.Code });
        model.Entity<ProjectRule>().Ignore(r => r.Definition);

        // Cada revisão e seu histórico formam uma unidade versionada. O filtro de acesso usa as colunas indexadas.
        model.Entity<ReviewRecord>(record =>
        {
            record.Property(r => r.Id).ValueGeneratedNever();
            record.Property(r => r.Version).IsConcurrencyToken();
            record.Property(r => r.Value).HasColumnType("jsonb")
                .HasConversion(value => Encode(value), json => Decode<Review>(json));
            record.HasIndex(r => new { r.ProjectId, r.ExternalId }).IsUnique();
            record.HasIndex(r => r.AuthorId);
            record.HasOne<Project>().WithMany().HasForeignKey(r => r.ProjectId);
            record.HasOne<Account>().WithMany().HasForeignKey(r => r.AuthorId);
        });
        model.Entity<PipelineReport>(report =>
        {
            report.HasKey(r => new { r.ProjectId, r.ExternalId, r.Sha });
            report.Property(r => r.Checks).HasColumnType("jsonb")
                .HasConversion(value => Encode(value), json => Decode<List<Finding>>(json))
                .Metadata.SetValueComparer(new ValueComparer<List<Finding>>(
                    (a, b) => a!.SequenceEqual(b!), checks => checks.Count, checks => checks.ToList()));
        });
        model.Entity<DeliveryJob>(job =>
        {
            job.HasIndex(j => new { j.State, j.DueUtc });
            job.Property(j => j.Version).IsConcurrencyToken();
            job.Property(j => j.State).HasConversion<string>();
            job.Property(j => j.Kind).HasConversion<string>();
        });
    }

    private static string Encode<T>(T data) => JsonSerializer.Serialize(data);
    private static T Decode<T>(string json) => JsonSerializer.Deserialize<T>(json)!;
}
