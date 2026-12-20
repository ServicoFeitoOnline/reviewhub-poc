using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal static class FabricaEntregas
{
    public static Entrega ParaRevisao(Revisao revisao, TipoEntrega tipo) => new()
    {
        Tipo = tipo,
        ProjetoId = revisao.ProjetoId,
        RevisaoId = revisao.Id,
        Sha = revisao.Sha,
        IdExterno = revisao.IdExterno
    };

    public static Entrega Sincronizar(string projetoId, int idExterno) => new()
    {
        Tipo = TipoEntrega.Sincronizacao,
        ProjetoId = projetoId,
        IdExterno = idExterno
    };
}
