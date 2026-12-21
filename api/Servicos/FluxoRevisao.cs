using ReviewHub.Dominio;
using ReviewHub.Servicos.Local;

namespace ReviewHub.Servicos;

internal static class FluxoRevisao
{
    public const int LimiteMotivo = 500;
    public const string AutorSistema = "system";

    public static RegistroRevisao AtualizarRegistro(RegistroRevisao registro, Revisao nova)
    {
        Revisao atual = registro.Revisao;
        if (nova.Id != atual.Id || nova.ProjetoId != atual.ProjetoId ||
            nova.AutorId != atual.AutorId || nova.IdExterno != atual.IdExterno)
        {
            throw new InvalidOperationException("A identidade do PR não pode ser alterada.");
        }

        return registro with { Revisao = nova, Versao = registro.Versao + 1 };
    }

    public static Revisao Criar(
        int id, string projetoId, AutorRevisao autor, string titulo, string branch, string destino,
        string sha, List<Verificacao> verificacoes, DateTimeOffset agora, int? idExterno = null, string? url = null)
    {
        if (string.IsNullOrWhiteSpace(projetoId) || string.IsNullOrWhiteSpace(autor.Id) ||
            string.IsNullOrWhiteSpace(titulo) || string.IsNullOrWhiteSpace(branch) || string.IsNullOrWhiteSpace(destino))
        {
            throw new RegraNegocioException("Informe projeto, autor, título e branches do PR.");
        }

        List<Verificacao> resultados = ResultadosRevisao.Validar(sha, verificacoes);
        EventoRevisao abertura = new(agora, autor.Id, $"Abriu o PR no commit {sha}.", TipoEvento.Commit);
        Revisao revisao = new(id, projetoId, autor.Id, titulo.Trim(), branch, destino, sha, agora,
            resultados, [abertura], idExterno, url);
        ResultadosRevisao.Registrar(revisao);
        return revisao;
    }

    public static Revisao Encerrar(Revisao revisao, DateTimeOffset agora)
    {
        if (revisao.Encerrada) return revisao;

        EventoRevisao evento = new(agora, AutorSistema, "PR encerrado no repositório.", TipoEvento.Revisao);
        return revisao with
        {
            Encerrada = true,
            AtualizadoEm = agora,
            Historico = [.. revisao.Historico, evento]
        };
    }

    // A troca de destino pode mudar o diff sem alterar o SHA.
    public static Revisao Reiniciar(
        Revisao revisao, string sha, string destino, List<Verificacao> verificacoes, DateTimeOffset agora)
    {
        string motivo = revisao.Encerrada
            ? $"PR reaberto para {destino}."
            : $"Destino alterado de {revisao.Destino} para {destino}.";
        EventoRevisao evento = new(agora, AutorSistema, $"{motivo} Nova revisão do commit {sha}.", TipoEvento.Revisao);
        Revisao nova = revisao with
        {
            Encerrada = false,
            ExecucaoInvalidada = null,
            Destino = destino,
            Sha = sha,
            AtualizadoEm = agora,
            Verificacoes = ResultadosRevisao.Validar(sha, verificacoes),
            Historico = [.. revisao.Historico, evento]
        };
        ResultadosRevisao.Registrar(nova);
        return nova;
    }

    public static Revisao Revisar(Revisao revisao, string sha, List<Verificacao> verificacoes, DateTimeOffset agora)
    {
        string alteracao = revisao.Sha == sha ? $"Nova análise do commit {sha}." : $"Novo commit {sha}.";
        return Revisar(revisao, sha, verificacoes, agora, AutorSistema, alteracao);
    }

    private static Revisao Revisar(
        Revisao revisao, string sha, List<Verificacao> verificacoes, DateTimeOffset agora, string autorId, string alteracao)
    {
        bool mesmoCommit = revisao.Sha == sha;
        List<Verificacao> resultados = ResultadosRevisao.Validar(sha, verificacoes, mesmoCommit ? revisao.Verificacoes : []);
        if (mesmoCommit && resultados.Count == revisao.Verificacoes.Count && resultados.All(revisao.Verificacoes.Contains))
        {
            return revisao;
        }

        TipoEvento tipo = mesmoCommit ? TipoEvento.Revisao : TipoEvento.Commit;
        EventoRevisao evento = new(agora, autorId, alteracao, tipo);
        Revisao revisaoAtualizada = revisao with
        {
            Sha = sha,
            ExecucaoInvalidada = mesmoCommit ? revisao.ExecucaoInvalidada : null,
            AtualizadoEm = agora,
            Verificacoes = resultados,
            Historico = [.. revisao.Historico, evento]
        };
        ResultadosRevisao.Registrar(revisaoAtualizada, mesmoCommit ? revisao : null);
        return revisaoAtualizada;
    }

    // O mesmo conjunto de ações orienta a interface e valida cada comando recebido.
    public static IReadOnlyList<AcaoRevisao> AcoesDisponiveis(
        Revisao revisao, AutorRevisao usuario, string? verificacaoId)
    {
        if (revisao.Encerrada) return [];

        bool ehAutor = usuario.Id == revisao.AutorId;
        bool local = revisao.IdExterno is null;
        if (verificacaoId is null)
        {
            return local && ehAutor ? [AcaoRevisao.Commit] : [];
        }

        Verificacao? verificacao = revisao.Verificacoes.Find(item => item.Id == verificacaoId);
        if (verificacao is null) return [];
        if (verificacao.Id == RevisaoManual.Identificador)
        {
            return !ehAutor && usuario.Administrador && RevisaoManual.AguardandoDecisao(verificacao)
                ? [AcaoRevisao.Manual]
                : [];
        }

        if (verificacao.Nivel == EstadoRevisao.Pendente)
        {
            return local && (ehAutor || usuario.Administrador) ? [AcaoRevisao.TentarNovamente] : [];
        }
        if (!ehAutor)
        {
            return usuario.Administrador && verificacao.Resolucao == Resolucao.Solicitada
                ? [AcaoRevisao.Aceitar, AcaoRevisao.Recusar]
                : [];
        }

        if (verificacao.Nivel == EstadoRevisao.Aprovado ||
            verificacao.Resolucao is Resolucao.Ignorada or Resolucao.Aceita)
        {
            return [];
        }

        List<AcaoRevisao> acoes = [];
        if (verificacao.Nivel == EstadoRevisao.Aviso) acoes.Add(AcaoRevisao.Ignorar);
        if (verificacao.Nivel == EstadoRevisao.Bloqueado && verificacao.Resolucao != Resolucao.Solicitada)
        {
            acoes.Add(AcaoRevisao.Solicitar);
        }
        if (local) acoes.Add(AcaoRevisao.Corrigir);
        return acoes;
    }

    public static Revisao Aplicar(
        Revisao revisao, AutorRevisao usuario, AcaoRevisao acao, string? verificacaoId,
        string? motivo, DateTimeOffset agora)
    {
        if (!AcoesDisponiveis(revisao, usuario, verificacaoId).Contains(acao))
        {
            throw new AcessoNegadoException();
        }

        if (acao == AcaoRevisao.Commit)
        {
            string sha = RevisoesLocais.NovoSha(revisao.Sha);
            return Revisar(revisao, sha, revisao.Verificacoes, agora, usuario.Id,
                $"Enviou o commit {sha}. Nova revisão iniciada.");
        }

        Verificacao verificacao = revisao.Verificacoes.Single(item => item.Id == verificacaoId);
        if (acao is AcaoRevisao.Corrigir or AcaoRevisao.TentarNovamente)
        {
            bool novaTentativa = acao == AcaoRevisao.TentarNovamente;
            string sha = novaTentativa ? revisao.Sha : RevisoesLocais.NovoSha(revisao.Sha);
            string alteracao = novaTentativa
                ? $"Reiniciou a análise de {verificacao.Origem} no commit {sha}."
                : $"Enviou correção para {verificacao.Regra} no commit {sha}.";
            return Revisar(revisao, sha, RevisoesLocais.Resolver(revisao, verificacao), agora, usuario.Id, alteracao);
        }
        return Decidir(revisao, usuario, acao, verificacao, motivo, agora);
    }

    private static Revisao Decidir(
        Revisao revisao, AutorRevisao usuario, AcaoRevisao acao, Verificacao verificacao,
        string? motivo, DateTimeOffset agora)
    {
        string? comentario = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (comentario is null && acao != AcaoRevisao.Ignorar)
        {
            throw new RegraNegocioException("Informe uma justificativa para registrar a decisão.");
        }
        if (comentario?.Length > LimiteMotivo)
        {
            throw new RegraNegocioException($"Use até {LimiteMotivo} caracteres no comentário.");
        }

        (Verificacao atualizada, string descricao) = acao switch
        {
            AcaoRevisao.Solicitar => (
                verificacao with { Resolucao = Resolucao.Solicitada, Motivo = comentario, Decisao = null },
                "Solicitou uma exceção"),
            AcaoRevisao.Aceitar => (
                verificacao with { Resolucao = Resolucao.Aceita, Decisao = comentario }, "Aprovou a exceção"),
            AcaoRevisao.Recusar => (
                verificacao with { Resolucao = Resolucao.Recusada, Decisao = comentario }, "Recusou a exceção"),
            AcaoRevisao.Manual => (
                verificacao with { Resolucao = Resolucao.Manual, Decisao = comentario }, "Concluiu a revisão humana"),
            AcaoRevisao.Ignorar => (
                verificacao with { Resolucao = Resolucao.Ignorada, Motivo = comentario }, "Ignorou o aviso"),
            _ => throw new RegraNegocioException("Decisão inválida.")
        };

        TipoEvento tipo = acao switch
        {
            AcaoRevisao.Ignorar => TipoEvento.Aviso,
            AcaoRevisao.Manual => TipoEvento.Revisao,
            _ => TipoEvento.Excecao
        };
        string texto = $"{descricao} · {verificacao.Regra} · {verificacao.Titulo} ({revisao.Sha}).";
        EventoRevisao decisao = new(agora, usuario.Id, comentario is null ? texto : $"{texto} {comentario}", tipo, acao);
        Revisao resultado = revisao with
        {
            Verificacoes = revisao.Verificacoes.Select(item => item.Id == verificacao.Id ? atualizada : item).ToList(),
            Historico = [.. revisao.Historico, decisao],
            AtualizadoEm = agora
        };
        ResultadosRevisao.RegistrarAprovacao(resultado, revisao);
        return resultado;
    }
}
