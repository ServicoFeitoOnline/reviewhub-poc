using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal static class ResultadosRevisao
{
    internal static List<Verificacao> Validar(
        string sha, List<Verificacao> verificacoes, List<Verificacao>? anterioresDoCommit = null)
    {
        if (string.IsNullOrWhiteSpace(sha))
        {
            throw new RegraNegocioException("Informe o identificador do commit.");
        }

        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
        List<Verificacao> resultados = [];
        foreach (Verificacao verificacao in verificacoes)
        {
            if (string.IsNullOrWhiteSpace(verificacao.Id) || !ids.Add(verificacao.Id))
            {
                throw new RegraNegocioException("Cada verificação precisa de um identificador único no PR.");
            }
            ValidarVerificacao(verificacao);

            // Integrações não podem conceder exceções. Só o servidor pode reaproveitar uma
            // decisão anterior, para o mesmo commit e a mesma ocorrência sem alterações.
            Verificacao semDecisao = SemDecisao(verificacao);
            Verificacao? anterior = anterioresDoCommit?.Find(item => item.Id == semDecisao.Id);
            resultados.Add(anterior is not null && SemDecisao(anterior) == semDecisao ? anterior : semDecisao);
        }
        return resultados;
    }

    private static Verificacao SemDecisao(Verificacao verificacao) =>
        verificacao with { Resolucao = null, Motivo = null, Decisao = null };

    private static void ValidarVerificacao(Verificacao verificacao)
    {
        if (!Enum.IsDefined(verificacao.Origem) || !Enum.IsDefined(verificacao.Nivel) ||
            string.IsNullOrWhiteSpace(verificacao.Titulo) || string.IsNullOrWhiteSpace(verificacao.Regra))
        {
            throw new RegraNegocioException("Verificação inválida. Confira a origem, o nível, a regra e o título.");
        }

        if (verificacao is { Origem: OrigemVerificacao.IA, Nivel: EstadoRevisao.Bloqueado } &&
            (!CatalogoRegras.PermiteBloqueioPorIa(verificacao.Regra) ||
             string.IsNullOrWhiteSpace(verificacao.Arquivo) || verificacao.Linha is not > 0))
        {
            throw new RegraNegocioException($"O bloqueio por IA exige a regra {CodigosRegra.Arquitetura}, arquivo e linha.");
        }
    }

    internal static void Registrar(Revisao atual, Revisao? anterior = null)
    {
        foreach (Verificacao verificacao in atual.Verificacoes)
        {
            if (anterior?.Verificacoes.Contains(verificacao) == true) continue;
            string localizacao = verificacao.Arquivo is null ? "" : $" · {verificacao.Arquivo}";
            if (verificacao.Linha is not null) localizacao += $":{verificacao.Linha}";
            string regra = verificacao.Origem.ToString() == verificacao.Regra ? "" : $" · {verificacao.Regra}";
            string texto = $"{verificacao.Origem}{regra} · {verificacao.Titulo}{localizacao} ({atual.Sha}).";
            TipoEvento tipo = RevisaoManual.AguardandoDecisao(verificacao) ? TipoEvento.Excecao : TipoEvento.Revisao;
            atual.Historico.Add(new EventoRevisao(atual.AtualizadoEm, FluxoRevisao.AutorSistema, texto, tipo));
        }
        RegistrarAprovacao(atual, anterior);
    }

    internal static void RegistrarAprovacao(Revisao atual, Revisao? anterior)
    {
        if (SituacaoRevisao.Calcular(atual).Estado != EstadoRevisao.Aprovado) return;
        if (anterior is not null && SituacaoRevisao.Calcular(anterior).Estado == EstadoRevisao.Aprovado) return;

        List<string> motivos = [];
        if (atual.Verificacoes.Any(item => item.Resolucao == Resolucao.Manual)) motivos.Add("revisão humana");
        if (atual.Verificacoes.Any(item => item.Resolucao == Resolucao.Aceita)) motivos.Add("exceção aceita");
        if (atual.Verificacoes.Any(item => item.Resolucao == Resolucao.Ignorada)) motivos.Add("aviso ignorado");
        string descricao = motivos.Count == 0 ? "automaticamente" : "após " + string.Join(" e ", motivos);
        string texto = $"PR aprovado {descricao} no commit {atual.Sha}.";
        atual.Historico.Add(new EventoRevisao(atual.AtualizadoEm, FluxoRevisao.AutorSistema, texto, TipoEvento.Aprovacao));
    }
}
