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
    IIntegracaoGit git,
    IRevisorCodigo revisor) : IServicoSincronizacao
{
    private static readonly Verificacao AguardandoPipeline = new(
        "ci-pending", OrigemVerificacao.CI, EstadoRevisao.Pendente, "CI",
        "Aguardando a pipeline", "A integração contínua ainda não informou o resultado deste commit.");

    private static readonly Verificacao AguardandoRevisao = new(
        "ai-pending", OrigemVerificacao.IA, EstadoRevisao.Pendente, "IA",
        "Aguardando revisão", "A análise das alterações pela IA ainda não foi concluída.");

    public async Task<ResultadoEntrega> ExecutarAsync(Entrega entrega, Projeto projeto, CancellationToken token)
    {
        if (projeto.Local || entrega.ProjetoId != projeto.Id || entrega.IdExterno is not int idExterno)
            throw new IntegracaoException("Projeto ou pull request inválido para integração.");

        RegistroRevisao? registro = await revisoes.ObterPorIdExternoAsync(projeto.Id, idExterno, token);
        if (entrega.Tipo == TipoEntrega.Sincronizacao)
            return await SincronizarAsync(projeto, idExterno, registro, token);

        if (registro is null || registro.Id != entrega.RevisaoId || registro.Revisao.Sha != entrega.Sha)
            return new ResultadoEntrega(EstadoEntrega.Substituida);

        if (entrega.Tipo == TipoEntrega.Analise)
            return await AnalisarAsync(projeto, idExterno, registro, token);

        if (entrega.Tipo == TipoEntrega.Status)
        {
            Revisao revisao = registro.Revisao;
            await git.PublicarAsync(projeto.Alvo, revisao.Sha, revisao.Estado, token, revisao.Branch);
            return new ResultadoEntrega(EstadoEntrega.Concluida);
        }

        throw new IntegracaoException("Tipo de tarefa incompatível com o repositório.");
    }

    private async Task<ResultadoEntrega> SincronizarAsync(
        Projeto projeto, int idExterno, RegistroRevisao? registro, CancellationToken token)
    {
        DadosPullRequestDTO pr = await git.ObterAsync(projeto.Alvo, idExterno, token);
        Conta autor = await ObterAutorAsync(projeto, pr.ChaveAutor, registro?.AutorId, token);
        RelatorioPipeline? relatorio = await ObterRelatorioAsync(projeto.Id, pr, token);

        Revisao? anterior = registro?.Revisao;
        bool novoCommit = anterior?.Sha != pr.Sha;
        // A primeira execução da CI pode informar testes que já existiam fora do diff.
        bool exigeAnalise = relatorio is not null &&
            (novoCommit || registro?.ExecucaoAplicada is null || relatorio.ExecucaoDosTestes > registro.ExecucaoAplicada);

        List<Verificacao> verificacoes = relatorio is null ? [AguardandoPipeline] : [.. relatorio.Verificacoes];
        if (anterior is null || novoCommit || exigeAnalise)
            verificacoes.Add(AguardandoRevisao);
        else
            verificacoes.AddRange(anterior.Verificacoes.Where(item => item.Origem == OrigemVerificacao.IA));

        DateTimeOffset agora = DateTimeOffset.UtcNow;
        Revisao atual;
        if (registro is null)
        {
            int id = await revisoes.ProximoIdAsync(token);
            atual = FluxoRevisao.Criar(id, projeto.Id, autor.Autor, pr.Titulo, pr.Branch,
                pr.Destino, pr.Sha, verificacoes, agora, idExterno, pr.Url);
            registro = new RegistroRevisao(atual) { ExecucaoAplicada = relatorio?.Execucao };
        }
        else
        {
            atual = FluxoRevisao.Revisar(registro.Revisao, pr.Sha, verificacoes, agora) with
            {
                Titulo = pr.Titulo.Trim(),
                Branch = pr.Branch,
                Destino = pr.Destino,
                Url = pr.Url
            };
            if (anterior == atual && registro.ExecucaoAplicada == relatorio?.Execucao)
                return new ResultadoEntrega(EstadoEntrega.Concluida);

            registro.ExecucaoAplicada = relatorio?.Execucao;
            registro.Atualizar(atual);
        }

        List<Entrega> proximas = [];
        if (novoCommit || anterior?.Estado != atual.Estado)
            proximas.Add(Entrega.ParaRevisao(atual, TipoEntrega.Status));
        if (exigeAnalise)
            proximas.Add(Entrega.ParaRevisao(atual, TipoEntrega.Analise));
        return new ResultadoEntrega(EstadoEntrega.Concluida, registro) { Proximas = proximas };
    }

    private async Task<ResultadoEntrega> AnalisarAsync(
        Projeto projeto, int idExterno, RegistroRevisao registro, CancellationToken token)
    {
        if (registro.Revisao.EstadoIa != EstadoRevisao.Pendente)
            return new ResultadoEntrega(EstadoEntrega.Substituida);

        DadosPullRequestDTO pr = await git.ObterAsync(projeto.Alvo, idExterno, token);
        if (pr.Sha != registro.Revisao.Sha)
        {
            return new ResultadoEntrega(EstadoEntrega.Substituida)
            {
                Proximas = [Entrega.Sincronizar(projeto.Id, idExterno)]
            };
        }

        await ObterAutorAsync(projeto, pr.ChaveAutor, registro.AutorId, token);
        RelatorioPipeline relatorio = await ObterRelatorioAsync(projeto.Id, pr, token)
            ?? throw new IntegracaoException("A pipeline ainda não informou o resultado deste commit.");

        pr = pr with { TestesRelacionados = relatorio.TestesRelacionados };
        List<Verificacao> resultado = await RevisarCodigoAsync(projeto, pr, token);

        // Se os testes mudaram durante a análise, a IA precisa revisar o novo contexto.
        RelatorioPipeline ultimo = await ObterRelatorioAsync(projeto.Id, pr, token) ?? relatorio;
        if (ultimo.Execucao != relatorio.Execucao &&
            !ultimo.TestesRelacionados.SequenceEqual(relatorio.TestesRelacionados))
        {
            return new ResultadoEntrega(EstadoEntrega.Substituida)
            {
                Proximas = [Entrega.ParaRevisao(registro.Revisao, TipoEntrega.Analise)]
            };
        }

        List<Verificacao> verificacoes = [.. ultimo.Verificacoes, .. resultado];
        Revisao atual = FluxoRevisao.Revisar(registro.Revisao, pr.Sha, verificacoes, DateTimeOffset.UtcNow);
        registro.Atualizar(atual);
        registro.ExecucaoAplicada = ultimo.Execucao;
        return new ResultadoEntrega(EstadoEntrega.Concluida, registro)
        {
            Proximas = [Entrega.ParaRevisao(atual, TipoEntrega.Status)]
        };
    }

    private async Task<List<Verificacao>> RevisarCodigoAsync(
        Projeto projeto, DadosPullRequestDTO pr, CancellationToken token)
    {
        List<InstrucaoRevisaoDTO> regras = projeto.Regras
            .Where(regra => regra.Ativa && regra.Definicao.Origem == OrigemVerificacao.IA)
            .Select(regra => new InstrucaoRevisaoDTO(regra.Codigo, regra.Descricao, regra.Definicao.Bloqueante))
            .ToList();
        if (regras.Count == 0) throw new IntegracaoException("O projeto não possui uma regra de IA ativa.");

        List<Verificacao> resultado = await revisor.RevisarAsync(pr, regras, token);
        if (resultado.Count == 0 || resultado.Any(item => item.Origem != OrigemVerificacao.IA))
            throw new IntegracaoException("A análise não retornou um resultado válido.");

        return resultado;
    }

    private async Task<RelatorioPipeline?> ObterRelatorioAsync(
        string projetoId, DadosPullRequestDTO pr, CancellationToken token)
    {
        RelatorioPipeline? relatorio = await pipelines.ObterAsync(projetoId, pr.IdExterno, pr.Sha, token);
        if (relatorio is not null && (relatorio.Verificacoes.Count == 0 ||
            relatorio.Verificacoes.Any(item => item.Origem != OrigemVerificacao.CI)))
            throw new IntegracaoException("A pipeline enviou um resultado de origem inválida.");

        return relatorio;
    }

    private async Task<Conta> ObterAutorAsync(
        Projeto projeto, string chaveAutor, string? autorAnteriorId, CancellationToken token)
    {
        List<Conta> autores = await contas.BuscarAutoresAsync(projeto.Plataforma, chaveAutor, token);
        if (autores.Count != 1 || !autores[0].TemAcesso(projeto.Id) || autores[0].Perfil == Perfil.Gestor)
            throw new IntegracaoException("Vincule o autor do PR a uma conta ativa com acesso de escrita ao projeto.");

        Conta autor = autores[0];
        if (autorAnteriorId is not null && autorAnteriorId != autor.Id)
            throw new IntegracaoException("O autor do PR diverge da conta vinculada originalmente.");

        return autor;
    }
}
