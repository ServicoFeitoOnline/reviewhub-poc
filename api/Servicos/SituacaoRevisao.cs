using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal sealed record SituacaoRevisao(
    EstadoRevisao Estado, EstadoRevisao EstadoCi, EstadoRevisao EstadoIa, bool TemSolicitacao)
{
    internal static bool MudouEstado(Revisao? anterior, Revisao atual) =>
        anterior is null || Calcular(anterior).Estado != Calcular(atual).Estado;

    internal static SituacaoRevisao Calcular(Revisao revisao)
    {
        EstadoRevisao estadoCi = EstadoPorOrigem(revisao, OrigemVerificacao.CI);
        EstadoRevisao estadoIa = EstadoPorOrigem(revisao, OrigemVerificacao.IA);
        bool temSolicitacao = !revisao.Encerrada && revisao.Verificacoes.Any(item =>
            item.Resolucao == Resolucao.Solicitada || RevisaoManual.AguardandoDecisao(item));
        return new SituacaoRevisao(Consolidar([estadoCi, estadoIa]), estadoCi, estadoIa, temSolicitacao);
    }

    private static EstadoRevisao EstadoPorOrigem(Revisao revisao, OrigemVerificacao origem) =>
        Consolidar(revisao.Verificacoes.Where(item => item.Origem == origem).Select(EstadoEfetivo));

    private static EstadoRevisao EstadoEfetivo(Verificacao verificacao) =>
        (verificacao.Nivel, verificacao.Resolucao) switch
        {
            (EstadoRevisao.Bloqueado, Resolucao.Aceita) => EstadoRevisao.Aprovado,
            (EstadoRevisao.Aviso, Resolucao.Ignorada) => EstadoRevisao.Aprovado,
            (EstadoRevisao.Pendente, Resolucao.Manual) when verificacao is
            { Origem: OrigemVerificacao.IA, Id: RevisaoManual.Identificador } => EstadoRevisao.Aprovado,
            _ => verificacao.Nivel
        };

    // A ausência de resultado de uma das origens nunca libera o PR.
    private static EstadoRevisao Consolidar(IEnumerable<EstadoRevisao> resultados)
    {
        HashSet<EstadoRevisao> estados = resultados.ToHashSet();
        if (estados.Contains(EstadoRevisao.Bloqueado)) return EstadoRevisao.Bloqueado;
        if (estados.Count == 0 || estados.Contains(EstadoRevisao.Pendente)) return EstadoRevisao.Pendente;
        if (estados.Contains(EstadoRevisao.Aviso)) return EstadoRevisao.Aviso;
        return EstadoRevisao.Aprovado;
    }
}
