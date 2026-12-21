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
    private const int LimiteDestino = 255;

    private string? ObterChave(string projetoId)
    {
        return configuracao[$"Integrations:Projects:{projetoId}:CiKey"];
    }

    public bool ChaveConfigurada(string projetoId)
    {
        string? chave = ObterChave(projetoId);
        return chave is not null && chave.Length >= TamanhoMinimoChave;
    }

    public bool ChaveValida(string projetoId, string chave)
    {
        string? esperada = ObterChave(projetoId);
        if (esperada is null || esperada.Length < TamanhoMinimoChave)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(esperada),
            Encoding.UTF8.GetBytes(chave));
    }

    public async Task<DecisaoPipelineDTO?> ConsultarAsync(
        string projetoId,
        int idExterno,
        string sha,
        long execucao,
        CancellationToken token)
    {
        string commit = IntegracaoGit.ValidarSha(sha).ToLowerInvariant();
        RelatorioPipeline? relatorio = await pipelines.ObterAsync(projetoId, idExterno, commit, token);
        if (relatorio is null)
        {
            throw new NaoEncontradoException();
        }

        if (relatorio.Execucao != execucao)
        {
            return null;
        }

        RegistroRevisao? registro = await revisoes.ObterPorIdExternoAsync(projetoId, idExterno, token);
        EstadoRevisao estado = EstadoRevisao.Pendente;
        if (registro is not null && CorrespondeARevisao(relatorio, registro))
        {
            estado = SituacaoRevisao.Calcular(registro.Revisao).Estado;
        }

        return new DecisaoPipelineDTO(estado, commit, execucao, PodeIntegrar: estado == EstadoRevisao.Aprovado);
    }

    internal static bool CorrespondeARevisao(RelatorioPipeline relatorio, RegistroRevisao registro)
    {
        Revisao revisao = registro.Revisao;
        if (revisao.Encerrada || revisao.Sha != relatorio.Sha || registro.ExecucaoAplicada != relatorio.Execucao)
        {
            return false;
        }

        return DestinoValido(relatorio, revisao.Destino, revisao.ExecucaoInvalidada);
    }

    internal static bool DestinoValido(RelatorioPipeline relatorio, string destino, long? execucaoInvalidada)
    {
        // Sem o destino, uma execução atrasada pode parecer válida após a reabertura do mesmo commit.
        if (relatorio.Destino is null)
        {
            return execucaoInvalidada is null;
        }

        return relatorio.Destino == destino && relatorio.Execucao > execucaoInvalidada.GetValueOrDefault();
    }

    public async Task<bool> RegistrarAsync(string projetoId, ExecucaoPipelineDTO entrada, CancellationToken token)
    {
        if (entrada is null ||
            entrada.IdExterno <= 0 ||
            entrada.Execucao <= 0 ||
            entrada.Resultados is null ||
            entrada.Resultados.Count == 0 ||
            entrada.Resultados.Count > LimiteResultados ||
            string.IsNullOrWhiteSpace(entrada.Sha))
        {
            throw new RegraNegocioException("Informe o PR, SHA, número da execução e resultados da CI.");
        }

        string sha = IntegracaoGit.ValidarSha(entrada.Sha).ToLowerInvariant();
        Projeto? projeto = await projetos.ObterComRegrasAsync(projetoId, token);
        if (projeto is null || projeto.Local)
        {
            throw new NaoEncontradoException();
        }

        string? destino = await ValidarDestinoAsync(projetoId, entrada, sha, token);
        RelatorioPipeline relatorio = new()
        {
            ProjetoId = projetoId,
            IdExterno = entrada.IdExterno,
            Sha = sha,
            Execucao = entrada.Execucao,
            Destino = destino,
            Verificacoes = ValidarResultados(projeto, entrada.Resultados),
            TestesRelacionados = ValidarTestes(entrada.TestesRelacionados)
        };

        Entrega sincronizacao = FabricaEntregas.Sincronizar(projetoId, entrada.IdExterno);
        return await pipelines.RegistrarSeMaisRecenteAsync(relatorio, sincronizacao, token);
    }

    private async Task<string?> ValidarDestinoAsync(
        string projetoId,
        ExecucaoPipelineDTO entrada,
        string sha,
        CancellationToken token)
    {
        if (entrada.Destino is not null)
        {
            return Validacao.Obrigatorio(entrada.Destino, "o destino", LimiteDestino);
        }

        RegistroRevisao? registro = await revisoes.ObterPorIdExternoAsync(projetoId, entrada.IdExterno, token);
        if (registro?.Revisao.Sha == sha && registro.Revisao.ExecucaoInvalidada.HasValue)
        {
            throw new RegraNegocioException(
                "Informe a branch de destino em target para revisar novamente este commit.");
        }

        return null;
    }

    private static List<string> ValidarTestes(List<string>? testes)
    {
        if (testes is null)
        {
            return [];
        }

        if (testes.Count > LimiteTestesRelacionados)
        {
            throw new RegraNegocioException(
                $"Informe no máximo {LimiteTestesRelacionados} testes relacionados ao PR.");
        }

        SortedSet<string> nomes = new(StringComparer.Ordinal);
        foreach (string teste in testes)
        {
            string nome = Validacao.Obrigatorio(teste, "o nome do teste", LimiteNomeTeste);
            nomes.Add(nome);
        }

        return nomes.ToList();
    }

    private static List<Verificacao> ValidarResultados(Projeto projeto, List<ResultadoRegraDTO> resultados)
    {
        HashSet<string> codigosCi = [];
        foreach (RegraProjeto regra in projeto.Regras)
        {
            if (CatalogoRegras.Obter(regra.Codigo).Origem == OrigemVerificacao.CI)
            {
                codigosCi.Add(regra.Codigo);
            }
        }

        const string resultadoInvalido = "A CI deve informar uma única vez cada regra conhecida e seu resultado.";
        Dictionary<string, ResultadoRegraDTO> resultadosPorCodigo = [];
        foreach (ResultadoRegraDTO resultado in resultados)
        {
            if (resultado is null || resultado.Passou is null || string.IsNullOrWhiteSpace(resultado.Codigo))
            {
                throw new RegraNegocioException(resultadoInvalido);
            }

            if (!codigosCi.Contains(resultado.Codigo) || resultadosPorCodigo.ContainsKey(resultado.Codigo))
            {
                throw new RegraNegocioException(resultadoInvalido);
            }

            resultadosPorCodigo.Add(resultado.Codigo, resultado);
        }

        // A CI pode enviar regras desativadas, mas só as ativas participam da decisão.
        List<Verificacao> verificacoes = [];
        foreach (RegraProjeto regra in projeto.Regras)
        {
            if (!regra.Ativa || !codigosCi.Contains(regra.Codigo))
            {
                continue;
            }

            if (!resultadosPorCodigo.TryGetValue(regra.Codigo, out ResultadoRegraDTO? resultado))
            {
                throw new RegraNegocioException($"Resultado ausente para {regra.Codigo}.");
            }

            if (resultado.Passou == false)
            {
                verificacoes.Add(CriarFalha(resultado));
            }
        }

        if (verificacoes.Count == 0)
        {
            verificacoes.Add(new Verificacao(
                "ci-ok",
                OrigemVerificacao.CI,
                EstadoRevisao.Aprovado,
                "CI",
                "Verificações concluídas",
                "A pipeline concluiu todas as verificações obrigatórias."));
        }

        return verificacoes;
    }

    private static Verificacao CriarFalha(ResultadoRegraDTO resultado)
    {
        if (resultado.Linha is <= 0)
        {
            throw new RegraNegocioException("Número de linha inválido.");
        }

        string detalhe = Validacao.Obrigatorio(resultado.Detalhe, "o motivo da falha", Validacao.LimiteRegra);
        string? sugestao = null;
        if (!string.IsNullOrWhiteSpace(resultado.Sugestao))
        {
            sugestao = Validacao.Obrigatorio(resultado.Sugestao, "a sugestão", Validacao.LimiteRegra);
        }

        DefinicaoRegra definicao = CatalogoRegras.Obter(resultado.Codigo);
        EstadoRevisao nivel = CatalogoRegras.NivelDaFalha(definicao);

        return new Verificacao(
            $"ci-{resultado.Codigo}",
            OrigemVerificacao.CI,
            nivel,
            resultado.Codigo,
            definicao.Titulo,
            detalhe,
            Validacao.Opcional(resultado.Arquivo),
            resultado.Linha,
            sugestao);
    }
}
