using ReviewHub.Dominio;

namespace ReviewHub.Servicos.Interfaces;

public interface IServicoEmail
{
    bool Configurado { get; }

    Task<EstadoEntrega> EnviarAsync(Entrega entrega, CancellationToken token);
}
