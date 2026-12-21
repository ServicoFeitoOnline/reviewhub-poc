using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal static class FabricaEntregas
{
    public static Entrega ParaRevisao(Revisao revisao, TipoEntrega tipo)
    {
        return new Entrega
        {
            Tipo = tipo,
            ProjetoId = revisao.ProjetoId,
            RevisaoId = revisao.Id,
            Sha = revisao.Sha,
            IdExterno = revisao.IdExterno
        };
    }

    public static Entrega Sincronizar(string projetoId, int idExterno)
    {
        return new Entrega
        {
            Tipo = TipoEntrega.Sincronizacao,
            ProjetoId = projetoId,
            IdExterno = idExterno
        };
    }
}
