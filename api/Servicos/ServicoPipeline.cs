using System.Security.Cryptography;
using System.Text;
using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;
using ReviewHub.Validacoes;

namespace ReviewHub.Servicos;

public sealed class ServicoPipeline(
    IRepositorioProjetos projetos,
    IRepositorioPipelines pipelines,
    IRepositorioRevisoes revisoes,
    IConfiguration configuracao) : IServicoPipeline
{
    private const int TamanhoMinimoChave = 32;
    private const int LimiteResultados = 50;
    private const int LimiteTestesRelacionados = 100;
    private const int LimiteNomeTeste = 180;

    private string? ObterChave(string projetoId) =>
        configuracao[$"Integrations:Projects:{projetoId}:CiKey"];

    public bool ChaveConfigurada(string projetoId) =>
        ObterChave(projetoId) is { Length: >= TamanhoMinimoChave };

    public bool ChaveValida(string projetoId, string chave)
    {
        string? esperada = ObterChave(projetoId);
        return esperada is { Length: >= TamanhoMinimoChave } &&
            CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(esperada), Encoding.UTF8.GetBytes(chave));
    }

    public async Task<DecisaoPipelineDTO?> ConsultarAsync(
        string projetoId, int idExterno, string sha, long execucao, CancellationToken token)
    {
        string commit = IntegracaoGit.ValidarSha(sha).ToLowerInvariant();
        RelatorioPipeline relatorio = await pipelines.ObterAsync(projetoId, idExterno, commit, token)
            ?? throw new NaoEncontradoException();
        if (relatorio.Execucao != execucao) return null;

        RegistroRevisao? registro = await revisoes.ObterPorIdExternoAsync(projetoId, idExterno, token);
        EstadoRevisao estado = registro?.Revisao.Sha == commit && registro.ExecucaoAplicada == execucao
            ? SituacaoRevisao.Calcular(registro.Revisao).Estado : EstadoRevisao.Pendente;
        return new DecisaoPipelineDTO(estado, commit, execucao, PodeIntegrar: estado == EstadoRevisao.Aprovado);
    }

    public async Task<bool> RegistrarAsync(string projetoId, ExecucaoPipelineDTO entrada, CancellationToken token)
    {
        if (entrada is not { IdExterno: > 0, Execucao: > 0, Resultados.Count: > 0 and <= LimiteResultados } ||
            string.IsNullOrWhiteSpace(entrada.Sha))
            throw new RegraNegocioException("Informe o PR, SHA, número da execução e resultados da CI.");

        string sha = IntegracaoGit.ValidarSha(entrada.Sha).ToLowerInvariant();
        Projeto? projeto = await projetos.ObterComRegrasAsync(projetoId, token);
        if (projeto is null || projeto.Local) throw new NaoEncontradoException();

        RelatorioPipeline relatorio = new()
        {
            ProjetoId = projetoId, IdExterno = entrada.IdExterno, Sha = sha, Execucao = entrada.Execucao,
            Verificacoes = ValidarResultados(projeto, entrada.Resultados),
            TestesRelacionados = ValidarTestes(entrada.TestesRelacionados)
        };
        Entrega sincronizacao = FabricaEntregas.Sincronizar(projetoId, entrada.IdExterno);
        return await pipelines.RegistrarSeMaisRecenteAsync(relatorio, sincronizacao, token);
    }

    private static List<string> ValidarTestes(List<string>? testes)
    {
        if (testes?.Count > LimiteTestesRelacionados)
            throw new RegraNegocioException($"Informe no máximo {LimiteTestesRelacionados} testes relacionados ao PR.");
        return (testes ?? []).Select(nome => Validacao.Obrigatorio(nome, "o nome do teste", LimiteNomeTeste))
            .Distinct().Order(StringComparer.Ordinal).ToList();
    }

    private static List<Verificacao> ValidarResultados(Projeto projeto, List<ResultadoRegraDTO> resultados)
    {
        RegraProjeto[] regras = projeto.Regras
            .Where(regra => CatalogoRegras.Obter(regra.Codigo).Origem == OrigemVerificacao.CI).ToArray();
        if (resultados.Any(r => r is null || r.Passou is null || string.IsNullOrWhiteSpace(r.Codigo)) ||
            resultados.Select(r => r.Codigo).Distinct().Count() != resultados.Count ||
            resultados.Any(resultado => !regras.Any(regra => regra.Codigo == resultado.Codigo)))
            throw new RegraNegocioException("A CI deve informar uma única vez cada regra conhecida e seu resultado.");

        List<Verificacao> verificacoes = [];
        foreach (RegraProjeto regra in regras.Where(r => r.Ativa))
        {
            ResultadoRegraDTO resultado = resultados.SingleOrDefault(r => r.Codigo == regra.Codigo)
                ?? throw new RegraNegocioException($"Resultado ausente para {regra.Codigo}.");
            if (resultado.Passou == true) continue;
            if (resultado.Linha is <= 0) throw new RegraNegocioException("Número de linha inválido.");

            string detalhe = Validacao.Obrigatorio(resultado.Detalhe, "o motivo da falha", Validacao.LimiteRegra);
            string? sugestao = string.IsNullOrWhiteSpace(resultado.Sugestao) ? null :
                Validacao.Obrigatorio(resultado.Sugestao, "a sugestão", Validacao.LimiteRegra);
            DefinicaoRegra definicao = CatalogoRegras.Obter(regra.Codigo);
            EstadoRevisao nivel = CatalogoRegras.NivelDaFalha(definicao);
            verificacoes.Add(new Verificacao($"ci-{regra.Codigo}", OrigemVerificacao.CI, nivel, regra.Codigo,
                definicao.Titulo, detalhe, Validacao.Opcional(resultado.Arquivo), resultado.Linha, sugestao));
        }
        if (verificacoes.Count == 0)
            verificacoes.Add(new Verificacao("ci-ok", OrigemVerificacao.CI, EstadoRevisao.Aprovado, "CI",
                "Verificações concluídas", "A pipeline concluiu todas as verificações obrigatórias."));
        return verificacoes;
    }
}
