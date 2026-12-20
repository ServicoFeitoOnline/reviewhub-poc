using Microsoft.EntityFrameworkCore;
using ReviewHub.Access;
using ReviewHub.Data;
using ReviewHub.Domain;
using ReviewHub.Integrations;

namespace ReviewHub.Delivery;

// Um consumidor por banco. O registro nasce na mesma transação da decisão do PR.
public sealed class DeliveryWorker(IServiceScopeFactory scopes, ILogger<DeliveryWorker> logger) : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan JobTimeout = TimeSpan.FromMinutes(4);
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromSeconds(15), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await ProcessNext(stoppingToken)) continue;
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Falha ao processar fila de integrações ({Category}).", error.GetType().Name);
            }
            await Task.Delay(IdleDelay, stoppingToken);
        }
    }

    private async Task<bool> ProcessNext(CancellationToken stoppingToken)
    {
        using IServiceScope scope = scopes.CreateScope();
        ReviewDb db = scope.ServiceProvider.GetRequiredService<ReviewDb>();
        DateTime now = DateTime.UtcNow;
        DeliveryJob? job = await db.Deliveries.Where(j => j.State == DeliveryState.Waiting && j.DueUtc <= now)
            .OrderBy(j => j.DueUtc).ThenBy(j => j.Id).FirstOrDefaultAsync(stoppingToken);
        if (job is null) return false;

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(JobTimeout);
        try
        {
            Project project = await db.Projects.AsNoTracking().Include(p => p.Rules)
                .SingleAsync(p => p.Id == job.ProjectId, timeout.Token);
            if (project.Local) throw new ProviderException("Integrações desativadas para este projeto.");
            job.State = job.Kind == TaskType.Email
                ? await scope.ServiceProvider.GetRequiredService<Mailer>().Send(job, timeout.Token)
                : await scope.ServiceProvider.GetRequiredService<RepositorySync>().Execute(job, project, timeout.Token);
            job.Error = null;
            job.Attempts++;
            job.Version = Guid.NewGuid();
            await db.SaveChangesAsync(stoppingToken);
        }
        catch (Exception error) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning("Tarefa {JobId} não concluída ({Category}).", job.Id, error.GetType().Name);
            // Descarte qualquer alteração parcial. Uma nova tentativa lê o estado atual do PR.
            db.ChangeTracker.Clear();
            DeliveryJob failed = await db.Deliveries.SingleAsync(j => j.Id == job.Id, stoppingToken);
            failed.Error = error is ProviderException or DomainException
                ? error.Message : "Falha na comunicação. Confira as configurações e tente novamente.";
            if (failed.Attempts < RetryDelays.Length)
                failed.DueUtc = DateTime.UtcNow + RetryDelays[failed.Attempts];
            else
                failed.State = DeliveryState.Failed;
            failed.Attempts++;
            failed.Version = Guid.NewGuid();
            await db.SaveChangesAsync(stoppingToken);
        }
        return true;
    }

    public static async Task<IResult> Retry(long id, Session session, ReviewDb db, CancellationToken token)
    {
        DeliveryJob? job = await db.Deliveries.FindAsync([id], token);
        if (job is null || !session.Current.CanManage(job.ProjectId)) throw new ForbiddenException();
        if (job.State != DeliveryState.Failed) throw new StaleDataException();
        job.Error = null;
        job.Attempts = 0;
        job.State = DeliveryState.Waiting;
        job.Version = Guid.NewGuid();
        job.DueUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        return Results.Accepted();
    }
}
