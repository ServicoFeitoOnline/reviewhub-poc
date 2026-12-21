using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal sealed record SituacaoRevisao(
    EstadoRevisao Estado,
    EstadoRevisao EstadoCi,
    EstadoRevisao EstadoIa,
    bool TemSolicitacao)
{
    internal static bool MudouEstado(Revisao? anterior, Revisao atual)
    {
        return anterior is null || Calcular(anterior).Estado != Calcular(atual).Estado;
    }

    internal static SituacaoRevisao Calcular(Revisao revisao)
    {
        HashSet<EstadoRevisao> resultadosCi = [];
        HashSet<EstadoRevisao> resultadosIa = [];
        bool temSolicitacao = false;

        foreach (Verificacao verificacao in revisao.Verificacoes)
        {
            EstadoRevisao estado = EstadoEfetivo(verificacao);

            if (verificacao.Origem == OrigemVerificacao.CI)
            {
                resultadosCi.Add(estado);
            }
            else if (verificacao.Origem == OrigemVerificacao.IA)
            {
                resultadosIa.Add(estado);
            }

            if (verificacao.Resolucao == Resolucao.Solicitada || RevisaoManual.AguardandoDecisao(verificacao))
            {
                temSolicitacao = true;
            }
        }

        EstadoRevisao estadoCi = Consolidar(resultadosCi);
        EstadoRevisao estadoIa = Consolidar(resultadosIa);
        EstadoRevisao estadoGeral = Consolidar([estadoCi, estadoIa]);

        return new SituacaoRevisao(estadoGeral, estadoCi, estadoIa, temSolicitacao && !revisao.Encerrada);
    }

    private static EstadoRevisao EstadoEfetivo(Verificacao verificacao)
    {
        if (verificacao.Nivel == EstadoRevisao.Bloqueado && verificacao.Resolucao == Resolucao.Aceita)
        {
            return EstadoRevisao.Aprovado;
        }

        if (verificacao.Nivel == EstadoRevisao.Aviso && verificacao.Resolucao == Resolucao.Ignorada)
        {
            return EstadoRevisao.Aprovado;
        }

        if (verificacao.Origem == OrigemVerificacao.IA &&
            verificacao.Id == RevisaoManual.Identificador &&
            verificacao.Nivel == EstadoRevisao.Pendente &&
            verificacao.Resolucao == Resolucao.Manual)
        {
            return EstadoRevisao.Aprovado;
        }

        return verificacao.Nivel;
    }

    private static EstadoRevisao Consolidar(IReadOnlyCollection<EstadoRevisao> resultados)
    {
        if (resultados.Contains(EstadoRevisao.Bloqueado))
        {
            return EstadoRevisao.Bloqueado;
        }

        // Um PR precisa de resultados das duas origens para ser aprovado.
        if (resultados.Count == 0 || resultados.Contains(EstadoRevisao.Pendente))
        {
            return EstadoRevisao.Pendente;
        }

        if (resultados.Contains(EstadoRevisao.Aviso))
        {
            return EstadoRevisao.Aviso;
        }

        return EstadoRevisao.Aprovado;
    }
}
