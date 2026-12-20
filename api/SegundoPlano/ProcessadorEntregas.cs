using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.SegundoPlano;

// Cada entrega usa um escopo próprio. A fila admite um consumidor por banco.
public sealed class ProcessadorEntregas(
    IServiceScopeFactory escopos,
    ILogger<ProcessadorEntregas> logger) : BackgroundService
{
    private static readonly TimeSpan IntervaloConsulta = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                using IServiceScope escopo = escopos.CreateScope();
                IServicoEntregas entregas = escopo.ServiceProvider.GetRequiredService<IServicoEntregas>();
                if (await entregas.ProcessarProximaAsync(token)) continue;
            }
            catch (Exception erro) when (!token.IsCancellationRequested)
            {
                logger.LogError("Falha ao processar fila de integrações ({Categoria}).", erro.GetType().Name);
            }

            await Task.Delay(IntervaloConsulta, token);
        }
    }
}
