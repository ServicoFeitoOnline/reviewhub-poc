using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoEmail
{
    bool Configurado { get; }

    Task TestarConexaoAsync(CancellationToken token);

    Task<EstadoEntrega> EnviarAsync(Entrega entrega, CancellationToken token);
}
