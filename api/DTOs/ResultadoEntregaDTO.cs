using ReviewHub.Dominio;

namespace ReviewHub.DTOs;

// Dados a gravar na mesma transação após as chamadas externas.
public sealed record ResultadoEntregaDTO(EstadoEntrega Estado, RegistroRevisao? Registro = null)
{
    public IReadOnlyList<Entrega> Proximas { get; init; } = [];
}
