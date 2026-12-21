using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoSincronizacao(
    IRepositorioRevisoes revisoes,
    IRepositorioContas contas,
    IRepositorioPipelines pipelines,
    IServicoPermissoes permissoes,
    IIntegracaoGit git,
    IRevisorCodigo revisor) : IServicoSincronizacao
{
    private static readonly Verificacao AguardandoPipeline = new(
        "ci-pending",
        OrigemVerificacao.CI,
        EstadoRevisao.Pendente,
        "CI",
        "Aguardando a pipeline",
        "A integração contínua ainda não informou o resultado deste commit.");

    private static readonly Verificacao AguardandoRevisao = new(
        "ai-pending",
        OrigemVerificacao.IA,
        EstadoRevisao.Pendente,
        "IA",
        "Aguardando revisão",
        "A análise das alterações pela IA ainda não foi concluída.");

    public async Task<ResultadoEntregaDTO> ExecutarAsync(Entrega entrega, Projeto projeto, CancellationToken token)
    {
        if (projeto.Local || entrega.ProjetoId != projeto.Id || entrega.IdExterno is not int idExterno)
        {
            throw new IntegracaoException("Projeto ou pull request inválido para integração.");
        }

        RegistroRevisao? registro = await revisoes.ObterPorIdExternoAsync(projeto.Id, idExterno, token);
        if (entrega.Tipo == TipoEntrega.Sincronizacao)
        {
            return await SincronizarAsync(projeto, idExterno, registro, token);
        }

        if (registro is null || registro.Revisao.Encerrada)
        {
            return new ResultadoEntregaDTO(EstadoEntrega.Substituida);
        }

        if (registro.Revisao.Id != entrega.RevisaoId || registro.Revisao.Sha != entrega.Sha)
        {
            return new ResultadoEntregaDTO(EstadoEntrega.Substituida);
        }

        if (entrega.Tipo == TipoEntrega.Analise)
        {
            return await AnalisarAsync(projeto, idExterno, registro, token);
        }

        if (entrega.Tipo == TipoEntrega.Status)
        {
            return await PublicarAsync(projeto, idExterno, registro, token);
        }

        throw new IntegracaoException("Tipo de tarefa incompatível com o repositório.");
    }

    private async Task<ResultadoEntregaDTO> SincronizarAsync(
        Projeto projeto,
        int idExterno,
        RegistroRevisao? registro,
        CancellationToken token)
    {
        AlvoRepositorio alvo = new(projeto);
        DadosPullRequestDTO? pr = await git.ObterAsync(alvo, idExterno, token, incluirDiff: false);
        if (pr is null)
        {
            return await EncerrarAsync(projeto.Id, idExterno, registro, token);
        }

        Revisao? anterior = registro?.Revisao;
        Conta autor = await ObterAutorAsync(projeto, pr.ChaveAutor, anterior?.AutorId, token);
        bool novoCommit = anterior?.Sha != pr.Sha;
        bool reiniciar = anterior is not null && (anterior.Encerrada || anterior.Destino != pr.Destino);

        // Ao reabrir o PR ou trocar o destino, o mesmo commit precisa de uma nova execução da CI.
        long? execucaoInvalidada = null;
        if (!novoCommit && registro is not null)
        {
            execucaoInvalidada = reiniciar ? UltimaExecucao(registro) : registro.Revisao.ExecucaoInvalidada;
        }

        RelatorioPipeline? relatorio = await ObterRelatorioAsync(projeto.Id, pr, execucaoInvalidada, token);
        bool mudouExecucao = registro?.ExecucaoAplicada != relatorio?.Execucao;

        // A CI pode informar testes que já existiam fora do diff.
        bool testesAtualizados = relatorio is not null &&
            (registro?.ExecucaoAplicada is null || relatorio.ExecucaoDosTestes > registro.ExecucaoAplicada);
        bool novaAnalise = novoCommit || reiniciar || testesAtualizados;
        List<Verificacao> verificacoes = MontarVerificacoes(relatorio, anterior, novaAnalise);

        Revisao atual;
        if (registro is null)
        {
            atual = await CriarRevisaoAsync(projeto.Id, idExterno, pr, autor, verificacoes, token);
            registro = new RegistroRevisao(atual);
        }
        else
        {
            atual = AtualizarRevisao(registro.Revisao, pr, verificacoes, reiniciar, execucaoInvalidada);
            if (anterior == atual && !mudouExecucao)
            {
                return new ResultadoEntregaDTO(EstadoEntrega.Concluida);
            }

            registro = FluxoRevisao.AtualizarRegistro(registro, atual);
        }

        registro = registro with { ExecucaoAplicada = relatorio?.Execucao };

        List<Entrega> proximas = [];
        if (novoCommit || reiniciar || mudouExecucao || SituacaoRevisao.MudouEstado(anterior, atual))
        {
            proximas.Add(FabricaEntregas.ParaRevisao(atual, TipoEntrega.Status));
        }

        if (novaAnalise && relatorio is not null)
        {
            proximas.Add(FabricaEntregas.ParaRevisao(atual, TipoEntrega.Analise));
        }

        return new ResultadoEntregaDTO(EstadoEntrega.Concluida, registro) { Proximas = proximas };
    }

    private async Task<Revisao> CriarRevisaoAsync(
        string projetoId,
        int idExterno,
        DadosPullRequestDTO pr,
        Conta autor,
        List<Verificacao> verificacoes,
        CancellationToken token)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        int id = await revisoes.ProximoIdAsync(token);

        return FluxoRevisao.Criar(
            id,
            projetoId,
            permissoes.ObterAutor(autor, projetoId),
            pr.Titulo,
            pr.Branch,
            pr.Destino,
            pr.Sha,
            verificacoes,
            agora,
            idExterno,
            pr.Url);
    }

    private static Revisao AtualizarRevisao(
        Revisao anterior,
        DadosPullRequestDTO pr,
        List<Verificacao> verificacoes,
        bool reiniciar,
        long? execucaoInvalidada)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        Revisao atual;
        if (reiniciar)
        {
            atual = FluxoRevisao.Reiniciar(anterior, pr.Sha, pr.Destino, verificacoes, agora);
        }
        else
        {
            atual = FluxoRevisao.Revisar(anterior, pr.Sha, verificacoes, agora);
        }

        return atual with
        {
            Titulo = pr.Titulo.Trim(),
            Branch = pr.Branch,
            ExecucaoInvalidada = execucaoInvalidada,
            Url = pr.Url
        };
    }

    private static List<Verificacao> MontarVerificacoes(
        RelatorioPipeline? relatorio,
        Revisao? anterior,
        bool novaAnalise)
    {
        List<Verificacao> verificacoes = [];
        if (relatorio is null)
        {
            verificacoes.Add(AguardandoPipeline);
        }
        else
        {
            verificacoes.AddRange(relatorio.Verificacoes);
        }

        if (novaAnalise || anterior is null)
        {
            verificacoes.Add(AguardandoRevisao);
            return verificacoes;
        }

        foreach (Verificacao item in anterior.Verificacoes)
        {
            if (item.Origem == OrigemVerificacao.IA)
            {
                verificacoes.Add(item);
            }
        }

        return verificacoes;
    }

    private static long UltimaExecucao(RegistroRevisao registro)
    {
        long invalidada = registro.Revisao.ExecucaoInvalidada.GetValueOrDefault();
        long aplicada = registro.ExecucaoAplicada.GetValueOrDefault();
        return Math.Max(invalidada, aplicada);
    }

    public async Task<RegistroRevisao?> PrepararEncerramentoAsync(
        string projetoId,
        EventoRepositorioDTO evento,
        CancellationToken token)
    {
        RegistroRevisao? registro = await revisoes.ObterPorIdExternoAsync(projetoId, evento.IdExterno, token);
        if (registro is null || registro.Revisao.UltimoEncerramento >= evento.OcorridoEm)
        {
            return null;
        }

        ResultadoEntregaDTO resultado = await EncerrarAsync(
            projetoId,
            evento.IdExterno,
            registro,
            token,
            evento.OcorridoEm);

        return resultado.Registro;
    }

    private async Task<ResultadoEntregaDTO> EncerrarAsync(
        string projetoId,
        int idExterno,
        RegistroRevisao? registro,
        CancellationToken token,
        DateTimeOffset? ocorridoEm = null)
    {
        if (registro is null)
        {
            return new ResultadoEntregaDTO(EstadoEntrega.Concluida);
        }

        // Uma CI atrasada pode chegar mesmo depois do evento de encerramento.
        Revisao revisao = registro.Revisao;
        RelatorioPipeline? ultimo = await pipelines.ObterAsync(projetoId, idExterno, revisao.Sha, token);
        long execucaoInvalidada = Math.Max(UltimaExecucao(registro), ultimo?.Execucao ?? 0);
        if (revisao.Encerrada && revisao.ExecucaoInvalidada == execucaoInvalidada && ocorridoEm is null)
        {
            return new ResultadoEntregaDTO(EstadoEntrega.Concluida);
        }

        Revisao encerrada = FluxoRevisao.Encerrar(revisao, DateTimeOffset.UtcNow) with
        {
            ExecucaoInvalidada = execucaoInvalidada,
            UltimoEncerramento = ocorridoEm ?? revisao.UltimoEncerramento
        };

        registro = FluxoRevisao.AtualizarRegistro(registro, encerrada) with { ExecucaoAplicada = null };
        return new ResultadoEntregaDTO(EstadoEntrega.Concluida, registro);
    }

    private async Task<ResultadoEntregaDTO> PublicarAsync(
        Projeto projeto,
        int idExterno,
        RegistroRevisao registro,
        CancellationToken token)
    {
        Revisao revisao = registro.Revisao;
        AlvoRepositorio alvo = new(projeto);
        DadosPullRequestDTO? pr = await git.ObterAsync(alvo, idExterno, token, incluirDiff: false);
        if (pr is null)
        {
            return await EncerrarAsync(projeto.Id, idExterno, registro, token);
        }

        if (pr.Sha != revisao.Sha || pr.Destino != revisao.Destino)
        {
            return Ressincronizar(projeto.Id, idExterno);
        }

        EstadoRevisao estado = SituacaoRevisao.Calcular(revisao).Estado;
        if (estado == EstadoRevisao.Aprovado)
        {
            RelatorioPipeline? relatorio = await pipelines.ObterAsync(projeto.Id, idExterno, pr.Sha, token);
            if (relatorio is null || !ServicoPipeline.CorrespondeARevisao(relatorio, registro))
            {
                return Ressincronizar(projeto.Id, idExterno);
            }
        }

        await git.PublicarAsync(alvo, pr.Sha, estado, token, pr.Branch);
        return new ResultadoEntregaDTO(EstadoEntrega.Concluida);
    }

    private static ResultadoEntregaDTO Ressincronizar(string projetoId, int idExterno)
    {
        return new ResultadoEntregaDTO(EstadoEntrega.Substituida)
        {
            Proximas = [FabricaEntregas.Sincronizar(projetoId, idExterno)]
        };
    }

    private async Task<ResultadoEntregaDTO> AnalisarAsync(
        Projeto projeto,
        int idExterno,
        RegistroRevisao registro,
        CancellationToken token)
    {
        Revisao revisao = registro.Revisao;
        if (registro.ExecucaoAplicada is null ||
            SituacaoRevisao.Calcular(revisao).EstadoIa != EstadoRevisao.Pendente)
        {
            return new ResultadoEntregaDTO(EstadoEntrega.Substituida);
        }

        AlvoRepositorio alvo = new(projeto);
        DadosPullRequestDTO? pr = await git.ObterAsync(alvo, idExterno, token);
        if (pr is null)
        {
            return await EncerrarAsync(projeto.Id, idExterno, registro, token);
        }

        if (pr.Sha != revisao.Sha || pr.Destino != revisao.Destino)
        {
            return Ressincronizar(projeto.Id, idExterno);
        }

        await ObterAutorAsync(projeto, pr.ChaveAutor, revisao.AutorId, token);
        RelatorioPipeline? relatorio = await ObterRelatorioAsync(projeto.Id, pr, revisao.ExecucaoInvalidada, token);
        if (relatorio is null)
        {
            return Ressincronizar(projeto.Id, idExterno);
        }

        pr = pr with { TestesRelacionados = relatorio.TestesRelacionados };
        List<Verificacao> resultado;
        try
        {
            resultado = await RevisarCodigoAsync(projeto, pr, token);
        }
        catch (Exception erro)
        {
            string mensagem = erro is IntegracaoException
                ? erro.Message
                : "Não foi possível concluir a análise pela IA.";

            throw new FalhaAnaliseException(mensagem, erro);
        }

        // A IA pode terminar depois de um novo commit, troca de destino ou reexecução da CI.
        DadosPullRequestDTO? confirmado = await git.ObterAsync(alvo, idExterno, token, incluirDiff: false);
        if (confirmado is null)
        {
            return await EncerrarAsync(projeto.Id, idExterno, registro, token);
        }

        if (confirmado.Sha != pr.Sha || confirmado.Destino != pr.Destino || confirmado.ChaveAutor != pr.ChaveAutor)
        {
            return Ressincronizar(projeto.Id, idExterno);
        }

        RelatorioPipeline? ultimo = await ObterRelatorioAsync(projeto.Id, pr, revisao.ExecucaoInvalidada, token);
        if (ultimo is null || !ultimo.TestesRelacionados.SequenceEqual(relatorio.TestesRelacionados))
        {
            return Ressincronizar(projeto.Id, idExterno);
        }

        List<Verificacao> verificacoes = [.. ultimo.Verificacoes, .. resultado];
        Revisao atual = FluxoRevisao.Revisar(revisao, pr.Sha, verificacoes, DateTimeOffset.UtcNow);
        registro = FluxoRevisao.AtualizarRegistro(registro, atual) with { ExecucaoAplicada = ultimo.Execucao };

        return new ResultadoEntregaDTO(EstadoEntrega.Concluida, registro)
        {
            Proximas = [FabricaEntregas.ParaRevisao(atual, TipoEntrega.Status)]
        };
    }

    private async Task<List<Verificacao>> RevisarCodigoAsync(
        Projeto projeto,
        DadosPullRequestDTO pr,
        CancellationToken token)
    {
        if (pr.ErroDiff is not null)
        {
            throw new IntegracaoException(pr.ErroDiff);
        }

        List<InstrucaoRevisaoDTO> instrucoes = [];
        Dictionary<string, DefinicaoRegra> regrasAtivas = [];
        foreach (RegraProjeto regra in projeto.Regras)
        {
            if (!regra.Ativa)
            {
                continue;
            }

            DefinicaoRegra definicao = CatalogoRegras.Obter(regra.Codigo);
            if (definicao.Origem == OrigemVerificacao.IA)
            {
                instrucoes.Add(new InstrucaoRevisaoDTO(regra.Codigo, regra.Descricao));
                regrasAtivas[regra.Codigo] = definicao;
            }
        }

        if (instrucoes.Count == 0)
        {
            throw new IntegracaoException("O projeto não possui uma regra de IA ativa.");
        }

        List<OcorrenciaRevisaoDTO> ocorrencias = await revisor.RevisarAsync(pr, instrucoes, token);
        return ValidarOcorrencias(ocorrencias, regrasAtivas);
    }

    private static List<Verificacao> ValidarOcorrencias(
        List<OcorrenciaRevisaoDTO> ocorrencias,
        Dictionary<string, DefinicaoRegra> regrasAtivas)
    {
        if (ocorrencias.Count == 0)
        {
            Verificacao aprovada = new(
                "ai-ok",
                OrigemVerificacao.IA,
                EstadoRevisao.Aprovado,
                "IA",
                "Revisão concluída",
                "A IA não identificou divergências em relação às regras do projeto.");

            return [aprovada];
        }

        List<Verificacao> verificacoes = [];
        foreach (OcorrenciaRevisaoDTO ocorrencia in ocorrencias)
        {
            if (ocorrencia.Codigo is null ||
                !regrasAtivas.TryGetValue(ocorrencia.Codigo, out DefinicaoRegra? regra))
            {
                throw new IntegracaoException("A revisão contém uma regra de IA inválida ou inativa.");
            }

            EstadoRevisao nivel = CatalogoRegras.NivelDaFalha(regra);
            verificacoes.Add(new Verificacao(
                $"ai-{verificacoes.Count + 1}",
                OrigemVerificacao.IA,
                nivel,
                ocorrencia.Codigo,
                ocorrencia.Titulo,
                ocorrencia.Detalhe,
                ocorrencia.Arquivo,
                ocorrencia.Linha,
                ocorrencia.Sugestao,
                Codigo: ocorrencia.CodigoFonte));
        }

        return verificacoes;
    }

    private async Task<RelatorioPipeline?> ObterRelatorioAsync(
        string projetoId,
        DadosPullRequestDTO pr,
        long? execucaoInvalidada,
        CancellationToken token)
    {
        RelatorioPipeline? relatorio = await pipelines.ObterAsync(projetoId, pr.IdExterno, pr.Sha, token);
        if (relatorio is null || !ServicoPipeline.DestinoValido(relatorio, pr.Destino, execucaoInvalidada))
        {
            return null;
        }

        const string origemInvalida = "A pipeline enviou um resultado de origem inválida.";
        if (relatorio.Verificacoes.Count == 0)
        {
            throw new IntegracaoException(origemInvalida);
        }

        foreach (Verificacao verificacao in relatorio.Verificacoes)
        {
            if (verificacao.Origem != OrigemVerificacao.CI)
            {
                throw new IntegracaoException(origemInvalida);
            }
        }

        return relatorio;
    }

    private async Task<Conta> ObterAutorAsync(
        Projeto projeto,
        string chaveAutor,
        string? autorAnteriorId,
        CancellationToken token)
    {
        List<Conta> autores = await contas.BuscarAutoresAsync(projeto.Plataforma, chaveAutor, token);
        if (autores.Count != 1 || !permissoes.PodeSerAutor(autores[0], projeto.Id))
        {
            throw new IntegracaoException(
                "Vincule o autor do PR a uma conta ativa com acesso de escrita ao projeto.");
        }

        Conta autor = autores[0];
        if (autorAnteriorId is not null && autorAnteriorId != autor.Id)
        {
            throw new IntegracaoException("O autor do PR diverge da conta vinculada originalmente.");
        }

        return autor;
    }
}
