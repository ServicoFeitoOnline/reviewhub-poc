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

        if (nova.Id != atual.Id ||
            nova.ProjetoId != atual.ProjetoId ||
            nova.AutorId != atual.AutorId ||
            nova.IdExterno != atual.IdExterno)
        {
            throw new InvalidOperationException("A identidade do PR não pode ser alterada.");
        }

        return registro with
        {
            Revisao = nova,
            Versao = registro.Versao + 1
        };
    }

    public static Revisao Criar(
        int id,
        string projetoId,
        AutorRevisao autor,
        string titulo,
        string branch,
        string destino,
        string sha,
        List<Verificacao> verificacoes,
        DateTimeOffset agora,
        int? idExterno = null,
        string? url = null)
    {
        if (string.IsNullOrWhiteSpace(projetoId) ||
            string.IsNullOrWhiteSpace(autor.Id) ||
            string.IsNullOrWhiteSpace(titulo) ||
            string.IsNullOrWhiteSpace(branch) ||
            string.IsNullOrWhiteSpace(destino))
        {
            throw new RegraNegocioException("Informe projeto, autor, título e branches do PR.");
        }

        List<Verificacao> resultados = ResultadosRevisao.Validar(sha, verificacoes);
        EventoRevisao abertura = new(agora, autor.Id, $"Abriu o PR no commit {sha}.", TipoEvento.Commit);

        Revisao revisao = new(
            Id: id,
            ProjetoId: projetoId,
            AutorId: autor.Id,
            Titulo: titulo.Trim(),
            Branch: branch,
            Destino: destino,
            Sha: sha,
            AtualizadoEm: agora,
            Verificacoes: resultados,
            Historico: [abertura],
            IdExterno: idExterno,
            Url: url);

        ResultadosRevisao.Registrar(revisao);
        return revisao;
    }

    public static Revisao Encerrar(Revisao revisao, DateTimeOffset agora)
    {
        if (revisao.Encerrada)
        {
            return revisao;
        }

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
        Revisao revisao,
        string sha,
        string destino,
        List<Verificacao> verificacoes,
        DateTimeOffset agora)
    {
        string motivo = revisao.Encerrada
            ? $"PR reaberto para {destino}."
            : $"Destino alterado de {revisao.Destino} para {destino}.";

        string texto = $"{motivo} Nova revisão do commit {sha}.";
        EventoRevisao evento = new(agora, AutorSistema, texto, TipoEvento.Revisao);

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

    public static Revisao Revisar(
        Revisao revisao,
        string sha,
        List<Verificacao> verificacoes,
        DateTimeOffset agora)
    {
        string alteracao = revisao.Sha == sha
            ? $"Nova análise do commit {sha}."
            : $"Novo commit {sha}.";

        return Revisar(revisao, sha, verificacoes, agora, AutorSistema, alteracao);
    }

    private static Revisao Revisar(
        Revisao revisao,
        string sha,
        List<Verificacao> verificacoes,
        DateTimeOffset agora,
        string autorId,
        string alteracao)
    {
        bool mesmoCommit = revisao.Sha == sha;
        Revisao? anteriorDoCommit = mesmoCommit ? revisao : null;
        List<Verificacao> resultados = ResultadosRevisao.Validar(sha, verificacoes, anteriorDoCommit?.Verificacoes);

        // O provedor pode reenviar os mesmos resultados em outra ordem.
        if (mesmoCommit && MesmasVerificacoes(revisao.Verificacoes, resultados))
        {
            return revisao;
        }

        TipoEvento tipo = mesmoCommit ? TipoEvento.Revisao : TipoEvento.Commit;
        EventoRevisao evento = new(agora, autorId, alteracao, tipo);

        Revisao atualizada = revisao with
        {
            Sha = sha,
            ExecucaoInvalidada = anteriorDoCommit?.ExecucaoInvalidada,
            AtualizadoEm = agora,
            Verificacoes = resultados,
            Historico = [.. revisao.Historico, evento]
        };

        ResultadosRevisao.Registrar(atualizada, anteriorDoCommit);
        return atualizada;
    }

    private static bool MesmasVerificacoes(List<Verificacao> anteriores, List<Verificacao> atuais)
    {
        if (anteriores.Count != atuais.Count)
        {
            return false;
        }

        foreach (Verificacao verificacao in atuais)
        {
            if (!anteriores.Contains(verificacao))
            {
                return false;
            }
        }

        return true;
    }

    // A interface e a API usam as mesmas permissões para cada ação.
    public static IReadOnlyList<AcaoRevisao> AcoesDisponiveis(
        Revisao revisao,
        AutorRevisao usuario,
        string? verificacaoId)
    {
        if (revisao.Encerrada)
        {
            return [];
        }

        bool ehAutor = usuario.Id == revisao.AutorId;
        bool projetoLocal = revisao.IdExterno is null;

        if (verificacaoId is null)
        {
            return projetoLocal && ehAutor ? [AcaoRevisao.Commit] : [];
        }

        Verificacao? verificacao = revisao.Verificacoes.Find(item => item.Id == verificacaoId);
        if (verificacao is null)
        {
            return [];
        }

        if (verificacao.Id == RevisaoManual.Identificador)
        {
            bool podeRevisar = usuario.Administrador && !ehAutor && RevisaoManual.AguardandoDecisao(verificacao);
            return podeRevisar ? [AcaoRevisao.Manual] : [];
        }

        if (verificacao.Nivel == EstadoRevisao.Pendente)
        {
            bool podeRepetir = projetoLocal && (ehAutor || usuario.Administrador);
            return podeRepetir ? [AcaoRevisao.TentarNovamente] : [];
        }

        if (ehAutor)
        {
            return AcoesDoAutor(verificacao, projetoLocal);
        }

        if (usuario.Administrador && verificacao.Resolucao == Resolucao.Solicitada)
        {
            return [AcaoRevisao.Aceitar, AcaoRevisao.Recusar];
        }

        return [];
    }

    private static List<AcaoRevisao> AcoesDoAutor(Verificacao verificacao, bool projetoLocal)
    {
        if (verificacao.Nivel == EstadoRevisao.Aprovado ||
            verificacao.Resolucao is Resolucao.Ignorada or Resolucao.Aceita)
        {
            return [];
        }

        List<AcaoRevisao> acoes = [];

        if (verificacao.Nivel == EstadoRevisao.Aviso)
        {
            acoes.Add(AcaoRevisao.Ignorar);
        }

        if (verificacao.Nivel == EstadoRevisao.Bloqueado && verificacao.Resolucao != Resolucao.Solicitada)
        {
            acoes.Add(AcaoRevisao.Solicitar);
        }

        if (projetoLocal)
        {
            acoes.Add(AcaoRevisao.Corrigir);
        }

        return acoes;
    }

    public static Revisao Aplicar(
        Revisao revisao,
        AutorRevisao usuario,
        AcaoRevisao acao,
        string? verificacaoId,
        string? motivo,
        DateTimeOffset agora)
    {
        IReadOnlyList<AcaoRevisao> permitidas = AcoesDisponiveis(revisao, usuario, verificacaoId);
        if (!permitidas.Contains(acao))
        {
            throw new AcessoNegadoException();
        }

        if (acao == AcaoRevisao.Commit)
        {
            string sha = RevisoesLocais.NovoSha(revisao.Sha);
            string texto = $"Enviou o commit {sha}. Nova revisão iniciada.";
            return Revisar(revisao, sha, revisao.Verificacoes, agora, usuario.Id, texto);
        }

        Verificacao verificacao = revisao.Verificacoes.Single(item => item.Id == verificacaoId);

        if (acao == AcaoRevisao.TentarNovamente)
        {
            List<Verificacao> resultados = RevisoesLocais.Resolver(revisao, verificacao);
            string texto = $"Reiniciou a análise de {verificacao.Origem} no commit {revisao.Sha}.";
            return Revisar(revisao, revisao.Sha, resultados, agora, usuario.Id, texto);
        }

        if (acao == AcaoRevisao.Corrigir)
        {
            string sha = RevisoesLocais.NovoSha(revisao.Sha);
            List<Verificacao> resultados = RevisoesLocais.Resolver(revisao, verificacao);
            string texto = $"Enviou correção para {verificacao.Regra} no commit {sha}.";
            return Revisar(revisao, sha, resultados, agora, usuario.Id, texto);
        }

        string? comentario = ValidarJustificativa(acao, motivo);
        return Decidir(revisao, usuario, acao, verificacao, comentario, agora);
    }

    private static string? ValidarJustificativa(AcaoRevisao acao, string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            if (acao == AcaoRevisao.Ignorar)
            {
                return null;
            }

            throw new RegraNegocioException("Informe uma justificativa para registrar a decisão.");
        }

        string comentario = motivo.Trim();
        if (comentario.Length > LimiteMotivo)
        {
            throw new RegraNegocioException($"Use até {LimiteMotivo} caracteres no comentário.");
        }

        return comentario;
    }

    private static Revisao Decidir(
        Revisao revisao,
        AutorRevisao usuario,
        AcaoRevisao acao,
        Verificacao verificacao,
        string? comentario,
        DateTimeOffset agora)
    {
        Verificacao atualizada;
        TipoEvento tipo;
        string descricao;

        switch (acao)
        {
            case AcaoRevisao.Solicitar:
                atualizada = verificacao with
                {
                    Resolucao = Resolucao.Solicitada,
                    Motivo = comentario,
                    Decisao = null
                };
                tipo = TipoEvento.Excecao;
                descricao = "Solicitou uma exceção";
                break;

            case AcaoRevisao.Aceitar:
                atualizada = verificacao with { Resolucao = Resolucao.Aceita, Decisao = comentario };
                tipo = TipoEvento.Excecao;
                descricao = "Aprovou a exceção";
                break;

            case AcaoRevisao.Recusar:
                atualizada = verificacao with { Resolucao = Resolucao.Recusada, Decisao = comentario };
                tipo = TipoEvento.Excecao;
                descricao = "Recusou a exceção";
                break;

            case AcaoRevisao.Manual:
                atualizada = verificacao with { Resolucao = Resolucao.Manual, Decisao = comentario };
                tipo = TipoEvento.Revisao;
                descricao = "Concluiu a revisão humana";
                break;

            case AcaoRevisao.Ignorar:
                atualizada = verificacao with { Resolucao = Resolucao.Ignorada, Motivo = comentario };
                tipo = TipoEvento.Aviso;
                descricao = "Ignorou o aviso";
                break;

            default:
                throw new RegraNegocioException("Decisão inválida.");
        }

        string texto = $"{descricao} · {verificacao.Regra} · {verificacao.Titulo} ({revisao.Sha}).";
        if (comentario is not null)
        {
            texto += $" {comentario}";
        }

        EventoRevisao decisao = new(agora, usuario.Id, texto, tipo, acao);
        List<Verificacao> verificacoes = [.. revisao.Verificacoes];
        int indice = verificacoes.IndexOf(verificacao);
        verificacoes[indice] = atualizada;

        Revisao resultado = revisao with
        {
            Verificacoes = verificacoes,
            Historico = [.. revisao.Historico, decisao],
            AtualizadoEm = agora
        };

        ResultadosRevisao.RegistrarAprovacao(resultado, revisao);
        return resultado;
    }
}
