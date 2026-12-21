using ReviewHub.Dominio;

namespace ReviewHub.Servicos;

internal static class ResultadosRevisao
{
    internal static List<Verificacao> Validar(
        string sha,
        List<Verificacao> verificacoes,
        List<Verificacao>? anterioresDoCommit = null)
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

            // Somente o servidor pode reaproveitar uma decisão do mesmo commit e da mesma ocorrência.
            Verificacao recebida = SemDecisao(verificacao);
            Verificacao? anterior = anterioresDoCommit?.Find(item => item.Id == recebida.Id);

            if (anterior is not null && SemDecisao(anterior) == recebida)
            {
                resultados.Add(anterior);
            }
            else
            {
                resultados.Add(recebida);
            }
        }

        return resultados;
    }

    private static Verificacao SemDecisao(Verificacao verificacao)
    {
        return verificacao with { Resolucao = null, Motivo = null, Decisao = null };
    }

    private static void ValidarVerificacao(Verificacao verificacao)
    {
        if (!Enum.IsDefined(verificacao.Origem) ||
            !Enum.IsDefined(verificacao.Nivel) ||
            string.IsNullOrWhiteSpace(verificacao.Titulo) ||
            string.IsNullOrWhiteSpace(verificacao.Regra))
        {
            throw new RegraNegocioException("Verificação inválida. Confira a origem, o nível, a regra e o título.");
        }

        if (verificacao.Origem != OrigemVerificacao.IA || verificacao.Nivel != EstadoRevisao.Bloqueado)
        {
            return;
        }

        bool regraBloqueante = CatalogoRegras.PermiteBloqueioPorIa(verificacao.Regra);
        bool temLocalizacao = !string.IsNullOrWhiteSpace(verificacao.Arquivo) && verificacao.Linha > 0;

        if (!regraBloqueante || !temLocalizacao)
        {
            throw new RegraNegocioException(
                $"O bloqueio por IA exige a regra {CodigosRegra.Arquitetura}, arquivo e linha.");
        }
    }

    internal static void Registrar(Revisao atual, Revisao? anterior = null)
    {
        foreach (Verificacao verificacao in atual.Verificacoes)
        {
            if (anterior is not null && anterior.Verificacoes.Contains(verificacao))
            {
                continue;
            }

            TipoEvento tipo = TipoEvento.Revisao;
            if (RevisaoManual.AguardandoDecisao(verificacao))
            {
                tipo = TipoEvento.Excecao;
            }

            string texto = DescreverVerificacao(verificacao, atual.Sha);
            EventoRevisao evento = new(atual.AtualizadoEm, FluxoRevisao.AutorSistema, texto, tipo);
            atual.Historico.Add(evento);
        }

        RegistrarAprovacao(atual, anterior);
    }

    private static string DescreverVerificacao(Verificacao verificacao, string sha)
    {
        string texto = verificacao.Origem.ToString();

        if (verificacao.Regra != texto)
        {
            texto += $" · {verificacao.Regra}";
        }

        texto += $" · {verificacao.Titulo}";

        if (verificacao.Arquivo is not null)
        {
            texto += $" · {verificacao.Arquivo}";
        }

        if (verificacao.Linha is not null)
        {
            texto += $":{verificacao.Linha}";
        }

        return $"{texto} ({sha}).";
    }

    internal static void RegistrarAprovacao(Revisao atual, Revisao? anterior)
    {
        if (SituacaoRevisao.Calcular(atual).Estado != EstadoRevisao.Aprovado)
        {
            return;
        }

        if (anterior is not null && SituacaoRevisao.Calcular(anterior).Estado == EstadoRevisao.Aprovado)
        {
            return;
        }

        string descricao = DescreverAprovacao(atual.Verificacoes);
        string texto = $"PR aprovado {descricao} no commit {atual.Sha}.";
        EventoRevisao evento = new(atual.AtualizadoEm, FluxoRevisao.AutorSistema, texto, TipoEvento.Aprovacao);
        atual.Historico.Add(evento);
    }

    private static string DescreverAprovacao(List<Verificacao> verificacoes)
    {
        HashSet<Resolucao> resolucoes = [];
        foreach (Verificacao verificacao in verificacoes)
        {
            if (verificacao.Resolucao.HasValue)
            {
                resolucoes.Add(verificacao.Resolucao.Value);
            }
        }

        List<string> motivos = [];

        if (resolucoes.Contains(Resolucao.Manual))
        {
            motivos.Add("revisão humana");
        }

        if (resolucoes.Contains(Resolucao.Aceita))
        {
            motivos.Add("exceção aceita");
        }

        if (resolucoes.Contains(Resolucao.Ignorada))
        {
            motivos.Add("aviso ignorado");
        }

        if (motivos.Count == 0)
        {
            return "automaticamente";
        }

        return "após " + string.Join(" e ", motivos);
    }
}
