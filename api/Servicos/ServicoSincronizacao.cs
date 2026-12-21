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
        "ci-pending", OrigemVerificacao.CI, EstadoRevisao.Pendente, "CI",
        "Aguardando a pipeline", "A integração contínua ainda não informou o resultado deste commit.");

    private static readonly Verificacao AguardandoRevisao = new(
        "ai-pending", OrigemVerificacao.IA, EstadoRevisao.Pendente, "IA",
        "Aguardando revisão", "A análise das alterações pela IA ainda não foi concluída.");

    public async Task<ResultadoEntregaDTO> ExecutarAsync(Entrega entrega, Projeto projeto, CancellationToken token)
    {
        if (projeto.Local || entrega.ProjetoId != projeto.Id || entrega.IdExterno is not int idExterno)
            throw new IntegracaoException("Projeto ou pull request inválido para integração.");

        RegistroRevisao? registro = await revisoes.ObterPorIdExternoAsync(projeto.Id, idExterno, token);
        if (entrega.Tipo == TipoEntrega.Sincronizacao)
            return await SincronizarAsync(projeto, idExterno, registro, token);

        if (registro is null || registro.Revisao.Encerrada ||
            registro.Revisao.Id != entrega.RevisaoId || registro.Revisao.Sha != entrega.Sha)
            return new ResultadoEntregaDTO(EstadoEntrega.Substituida);

        if (entrega.Tipo == TipoEntrega.Analise)
            return await AnalisarAsync(projeto, idExterno, registro, token);

        if (entrega.Tipo == TipoEntrega.Status)
            return await PublicarAsync(projeto, idExterno, registro, token);

        throw new IntegracaoException("Tipo de tarefa incompatível com o repositório.");
    }

    private async Task<ResultadoEntregaDTO> SincronizarAsync(
        Projeto projeto, int idExterno, RegistroRevisao? registro, CancellationToken token)
    {
        AlvoRepositorio alvo = new(projeto);
        DadosPullRequestDTO? pr = await git.ObterAsync(alvo, idExterno, token, incluirDiff: false);
        if (pr is null) return await EncerrarAsync(projeto.Id, idExterno, registro, token);

        Revisao? anterior = registro?.Revisao;
        Conta autor = await ObterAutorAsync(projeto, pr.ChaveAutor, anterior?.AutorId, token);
        bool novoCommit = anterior?.Sha != pr.Sha;
        bool reiniciar = anterior is not null && (anterior.Encerrada || anterior.Destino != pr.Destino);
        long? invalidada = novoCommit ? null : anterior?.ExecucaoInvalidada;
        if (reiniciar && !novoCommit && registro is not null)
            invalidada = UltimaExecucao(registro);

        RelatorioPipeline? relatorio = await ObterRelatorioAsync(projeto.Id, pr, invalidada, token);
        // A CI pode informar testes que já existiam fora do diff.
        bool testesAtualizados = relatorio is not null &&
            (registro?.ExecucaoAplicada is null || relatorio.ExecucaoDosTestes > registro.ExecucaoAplicada);
        bool novaAnalise = novoCommit || reiniciar || testesAtualizados;
        List<Verificacao> verificacoes = MontarVerificacoes(relatorio, novaAnalise ? null : anterior);

        DateTimeOffset agora = DateTimeOffset.UtcNow;
        Revisao atual;
        bool mudouExecucao = registro?.ExecucaoAplicada != relatorio?.Execucao;
        if (registro is null)
        {
            int id = await revisoes.ProximoIdAsync(token);
            atual = FluxoRevisao.Criar(id, projeto.Id, permissoes.ObterAutor(autor), pr.Titulo, pr.Branch,
                pr.Destino, pr.Sha, verificacoes, agora, idExterno, pr.Url);
            registro = new RegistroRevisao(atual) { ExecucaoAplicada = relatorio?.Execucao };
        }
        else
        {
            atual = reiniciar
                ? FluxoRevisao.Reiniciar(registro.Revisao, pr.Sha, pr.Destino, verificacoes, agora)
                : FluxoRevisao.Revisar(registro.Revisao, pr.Sha, verificacoes, agora);
            atual = atual with
            {
                Titulo = pr.Titulo.Trim(),
                Branch = pr.Branch,
                ExecucaoInvalidada = invalidada,
                Url = pr.Url
            };
            if (anterior == atual && !mudouExecucao)
                return new ResultadoEntregaDTO(EstadoEntrega.Concluida);

            registro = FluxoRevisao.AtualizarRegistro(registro, atual) with { ExecucaoAplicada = relatorio?.Execucao };
        }

        List<Entrega> proximas = [];
        if (novoCommit || reiniciar || mudouExecucao || SituacaoRevisao.MudouEstado(anterior, atual))
            proximas.Add(FabricaEntregas.ParaRevisao(atual, TipoEntrega.Status));
        if (novaAnalise && relatorio is not null)
            proximas.Add(FabricaEntregas.ParaRevisao(atual, TipoEntrega.Analise));
        return new ResultadoEntregaDTO(EstadoEntrega.Concluida, registro) { Proximas = proximas };
    }

    private static List<Verificacao> MontarVerificacoes(RelatorioPipeline? relatorio, Revisao? revisaoReutilizavel)
    {
        List<Verificacao> verificacoes = relatorio is null ? [AguardandoPipeline] : [.. relatorio.Verificacoes];
        if (revisaoReutilizavel is null)
        {
            verificacoes.Add(AguardandoRevisao);
        }
        else
        {
            verificacoes.AddRange(revisaoReutilizavel.Verificacoes.Where(item => item.Origem == OrigemVerificacao.IA));
        }
        return verificacoes;
    }

    private static long UltimaExecucao(RegistroRevisao registro) =>
        Math.Max(registro.Revisao.ExecucaoInvalidada.GetValueOrDefault(), registro.ExecucaoAplicada.GetValueOrDefault());

    public async Task<RegistroRevisao?> PrepararEncerramentoAsync(
        string projetoId, EventoRepositorioDTO evento, CancellationToken token)
    {
        RegistroRevisao? registro = await revisoes.ObterPorIdExternoAsync(projetoId, evento.IdExterno, token);
        if (registro is null || registro.Revisao.UltimoEncerramento >= evento.OcorridoEm) return null;

        ResultadoEntregaDTO resultado = await EncerrarAsync(projetoId, evento.IdExterno, registro, token, evento.OcorridoEm);
        return resultado.Registro;
    }

    private async Task<ResultadoEntregaDTO> EncerrarAsync(
        string projetoId, int idExterno, RegistroRevisao? registro, CancellationToken token,
        DateTimeOffset? ocorridoEm = null)
    {
        if (registro is null) return new ResultadoEntregaDTO(EstadoEntrega.Concluida);

        Revisao revisao = registro.Revisao;
        // Uma CI atrasada pode chegar mesmo depois do evento de encerramento.
        RelatorioPipeline? ultimo = await pipelines.ObterAsync(projetoId, idExterno, revisao.Sha, token);
        long invalidada = Math.Max(UltimaExecucao(registro), ultimo?.Execucao ?? 0);
        if (revisao.Encerrada && revisao.ExecucaoInvalidada == invalidada && ocorridoEm is null)
            return new ResultadoEntregaDTO(EstadoEntrega.Concluida);

        Revisao encerrada = FluxoRevisao.Encerrar(revisao, DateTimeOffset.UtcNow) with
        {
            ExecucaoInvalidada = invalidada,
            UltimoEncerramento = ocorridoEm ?? revisao.UltimoEncerramento
        };
        registro = FluxoRevisao.AtualizarRegistro(registro, encerrada) with { ExecucaoAplicada = null };
        return new ResultadoEntregaDTO(EstadoEntrega.Concluida, registro);
    }

    private async Task<ResultadoEntregaDTO> PublicarAsync(
        Projeto projeto, int idExterno, RegistroRevisao registro, CancellationToken token)
    {
        Revisao revisao = registro.Revisao;
        AlvoRepositorio alvo = new(projeto);
        DadosPullRequestDTO? pr = await git.ObterAsync(alvo, idExterno, token, incluirDiff: false);
        if (pr is null) return await EncerrarAsync(projeto.Id, idExterno, registro, token);
        if (pr.Sha != revisao.Sha || pr.Destino != revisao.Destino)
            return Ressincronizar(projeto.Id, idExterno);

        EstadoRevisao estado = SituacaoRevisao.Calcular(revisao).Estado;
        if (estado == EstadoRevisao.Aprovado)
        {
            RelatorioPipeline? relatorio = await pipelines.ObterAsync(projeto.Id, idExterno, pr.Sha, token);
            if (relatorio is null || !ServicoPipeline.CorrespondeARevisao(relatorio, registro))
                return Ressincronizar(projeto.Id, idExterno);
        }

        await git.PublicarAsync(alvo, pr.Sha, estado, token, pr.Branch);
        return new ResultadoEntregaDTO(EstadoEntrega.Concluida);
    }

    private static ResultadoEntregaDTO Ressincronizar(string projetoId, int idExterno) =>
        new(EstadoEntrega.Substituida) { Proximas = [FabricaEntregas.Sincronizar(projetoId, idExterno)] };

    private async Task<ResultadoEntregaDTO> AnalisarAsync(
        Projeto projeto, int idExterno, RegistroRevisao registro, CancellationToken token)
    {
        Revisao revisao = registro.Revisao;
        if (registro.ExecucaoAplicada is null || SituacaoRevisao.Calcular(revisao).EstadoIa != EstadoRevisao.Pendente)
            return new ResultadoEntregaDTO(EstadoEntrega.Substituida);

        AlvoRepositorio alvo = new(projeto);
        DadosPullRequestDTO? pr = await git.ObterAsync(alvo, idExterno, token);
        if (pr is null) return await EncerrarAsync(projeto.Id, idExterno, registro, token);
        if (pr.Sha != revisao.Sha || pr.Destino != revisao.Destino)
            return Ressincronizar(projeto.Id, idExterno);

        await ObterAutorAsync(projeto, pr.ChaveAutor, revisao.AutorId, token);
        RelatorioPipeline? relatorio = await ObterRelatorioAsync(projeto.Id, pr, revisao.ExecucaoInvalidada, token);
        if (relatorio is null) return Ressincronizar(projeto.Id, idExterno);

        pr = pr with { TestesRelacionados = relatorio.TestesRelacionados };
        List<Verificacao> resultado;
        try
        {
            resultado = await RevisarCodigoAsync(projeto, pr, token);
        }
        catch (Exception erro)
        {
            string mensagem = erro is IntegracaoException ? erro.Message : "Não foi possível concluir a análise pela IA.";
            throw new FalhaAnaliseException(mensagem, erro);
        }

        // A IA pode terminar depois de um novo commit, troca de destino ou reexecução da CI.
        DadosPullRequestDTO? confirmado = await git.ObterAsync(alvo, idExterno, token, incluirDiff: false);
        if (confirmado is null) return await EncerrarAsync(projeto.Id, idExterno, registro, token);
        if (confirmado.Sha != pr.Sha || confirmado.Destino != pr.Destino || confirmado.ChaveAutor != pr.ChaveAutor)
            return Ressincronizar(projeto.Id, idExterno);

        RelatorioPipeline? ultimo = await ObterRelatorioAsync(projeto.Id, pr, revisao.ExecucaoInvalidada, token);
        if (ultimo is null || !ultimo.TestesRelacionados.SequenceEqual(relatorio.TestesRelacionados))
            return Ressincronizar(projeto.Id, idExterno);

        List<Verificacao> verificacoes = [.. ultimo.Verificacoes, .. resultado];
        Revisao atual = FluxoRevisao.Revisar(registro.Revisao, pr.Sha, verificacoes, DateTimeOffset.UtcNow);
        registro = FluxoRevisao.AtualizarRegistro(registro, atual) with { ExecucaoAplicada = ultimo.Execucao };
        return new ResultadoEntregaDTO(EstadoEntrega.Concluida, registro)
        {
            Proximas = [FabricaEntregas.ParaRevisao(atual, TipoEntrega.Status)]
        };
    }

    private async Task<List<Verificacao>> RevisarCodigoAsync(
        Projeto projeto, DadosPullRequestDTO pr, CancellationToken token)
    {
        if (pr.ErroDiff is not null) throw new IntegracaoException(pr.ErroDiff);

        List<InstrucaoRevisaoDTO> regras = projeto.Regras
            .Where(regra => regra.Ativa && CatalogoRegras.Obter(regra.Codigo).Origem == OrigemVerificacao.IA)
            .Select(regra => new InstrucaoRevisaoDTO(regra.Codigo, regra.Descricao))
            .ToList();
        if (regras.Count == 0) throw new IntegracaoException("O projeto não possui uma regra de IA ativa.");

        List<OcorrenciaRevisaoDTO> ocorrencias = await revisor.RevisarAsync(pr, regras, token);
        if (ocorrencias.Count == 0)
        {
            return [new Verificacao("ai-ok", OrigemVerificacao.IA, EstadoRevisao.Aprovado, "IA",
                "Revisão concluída", "A IA não identificou divergências em relação às regras do projeto.")];
        }

        List<Verificacao> resultado = [];
        foreach (OcorrenciaRevisaoDTO ocorrencia in ocorrencias)
        {
            if (!regras.Any(regra => regra.Codigo == ocorrencia.Codigo))
                throw new IntegracaoException("A revisão contém uma regra de IA inválida ou inativa.");

            DefinicaoRegra definicao = CatalogoRegras.Obter(ocorrencia.Codigo);
            EstadoRevisao nivel = CatalogoRegras.NivelDaFalha(definicao);
            resultado.Add(new Verificacao($"ai-{resultado.Count + 1}", OrigemVerificacao.IA, nivel, ocorrencia.Codigo,
                ocorrencia.Titulo, ocorrencia.Detalhe, ocorrencia.Arquivo, ocorrencia.Linha, ocorrencia.Sugestao,
                Codigo: ocorrencia.CodigoFonte));
        }
        return resultado;
    }

    private async Task<RelatorioPipeline?> ObterRelatorioAsync(
        string projetoId, DadosPullRequestDTO pr, long? execucaoInvalidada, CancellationToken token)
    {
        RelatorioPipeline? relatorio = await pipelines.ObterAsync(projetoId, pr.IdExterno, pr.Sha, token);
        if (relatorio is null || !ServicoPipeline.DestinoValido(relatorio, pr.Destino, execucaoInvalidada))
            return null;

        if (relatorio.Verificacoes.Count == 0 || relatorio.Verificacoes.Any(item => item.Origem != OrigemVerificacao.CI))
            throw new IntegracaoException("A pipeline enviou um resultado de origem inválida.");

        return relatorio;
    }

    private async Task<Conta> ObterAutorAsync(
        Projeto projeto, string chaveAutor, string? autorAnteriorId, CancellationToken token)
    {
        List<Conta> autores = await contas.BuscarAutoresAsync(projeto.Plataforma, chaveAutor, token);
        if (autores.Count != 1 || !permissoes.PodeSerAutor(autores[0], projeto.Id))
            throw new IntegracaoException("Vincule o autor do PR a uma conta ativa com acesso de escrita ao projeto.");

        Conta autor = autores[0];
        if (autorAnteriorId is not null && autorAnteriorId != autor.Id)
            throw new IntegracaoException("O autor do PR diverge da conta vinculada originalmente.");

        return autor;
    }
}
