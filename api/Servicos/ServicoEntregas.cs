using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoEntregas(
    IRepositorioEntregas entregas,
    IRepositorioRevisoes revisoes,
    IRepositorioProjetos projetos,
    IServicoPermissoes permissoes,
    IServicoSincronizacao sincronizacao,
    IServicoEmail email,
    ILogger<ServicoEntregas> logger) : IServicoEntregas
{
    private static readonly TimeSpan TempoLimite = TimeSpan.FromMinutes(4);
    private static readonly TimeSpan[] IntervalosDeReenvio =
    [
        TimeSpan.FromSeconds(15),
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5)
    ];

    public async Task ReagendarAsync(long id, Conta solicitante, CancellationToken token)
    {
        Entrega? entrega = await entregas.ObterAsync(id, token);
        if (entrega is null || !permissoes.PodeAdministrar(solicitante, entrega.ProjetoId))
        {
            throw new AcessoNegadoException();
        }

        if (entrega.Estado != EstadoEntrega.Falhou)
        {
            throw new DadosDesatualizadosException();
        }

        entrega.Erro = null;
        entrega.Tentativas = 0;
        entrega.Estado = EstadoEntrega.Aguardando;
        entrega.AgendadaParaUtc = DateTime.UtcNow;

        await entregas.AtualizarAsync(entrega, token);
    }

    public async Task<bool> ProcessarProximaAsync(CancellationToken token)
    {
        Entrega? entrega = await entregas.ObterProximaAsync(DateTime.UtcNow, token);
        if (entrega is null)
        {
            return false;
        }

        Guid versaoInicial = entrega.Versao;
        using CancellationTokenSource prazo = CancellationTokenSource.CreateLinkedTokenSource(token);
        prazo.CancelAfter(TempoLimite);

        try
        {
            ResultadoEntregaDTO resultado = await ExecutarAsync(entrega, prazo.Token);

            entrega.Estado = resultado.Estado;
            entrega.Erro = null;
            entrega.Tentativas++;

            await entregas.SalvarResultadoAsync(entrega, resultado, token);
        }
        catch (Exception erro) when (!token.IsCancellationRequested)
        {
            logger.LogWarning(
                "Entrega {EntregaId} não concluída ({Categoria}).",
                entrega.Id,
                erro.GetType().Name);

            await RegistrarFalhaAsync(entrega.Id, versaoInicial, erro, token);
        }

        return true;
    }

    private async Task<ResultadoEntregaDTO> ExecutarAsync(Entrega entrega, CancellationToken token)
    {
        Projeto? projeto = await projetos.ObterComRegrasAsync(entrega.ProjetoId, token);
        if (projeto is null)
        {
            throw new IntegracaoException("O projeto da entrega não foi encontrado.");
        }

        if (projeto.Local)
        {
            throw new IntegracaoException("Integrações desativadas para este projeto.");
        }

        if (entrega.Tipo == TipoEntrega.Email)
        {
            EstadoEntrega estado = await email.EnviarAsync(entrega, token);
            return new ResultadoEntregaDTO(estado);
        }

        return await sincronizacao.ExecutarAsync(entrega, projeto, token);
    }

    private async Task RegistrarFalhaAsync(long id, Guid versaoInicial, Exception erro, CancellationToken token)
    {
        // Uma falha não deve sobrescrever uma decisão concorrente ou uma entrega já concluída.
        Entrega? entrega = await entregas.ObterAsync(id, token);
        if (entrega is null || entrega.Versao != versaoInicial)
        {
            return;
        }

        if (erro is IntegracaoException or RegraNegocioException or FalhaAnaliseException)
        {
            entrega.Erro = erro.Message;
        }
        else
        {
            entrega.Erro = "Falha na comunicação. Confira as configurações e tente novamente.";
        }

        if (entrega.Tentativas < IntervalosDeReenvio.Length)
        {
            TimeSpan intervalo = IntervalosDeReenvio[entrega.Tentativas];
            entrega.AgendadaParaUtc = DateTime.UtcNow + intervalo;
        }
        else
        {
            entrega.Estado = EstadoEntrega.Falhou;
        }

        entrega.Tentativas++;

        RegistroRevisao? encaminhado = await EncaminharFalhaDeAnaliseAsync(entrega, erro, token);
        ResultadoEntregaDTO resultado = new(entrega.Estado, encaminhado);
        await entregas.SalvarResultadoAsync(entrega, resultado, token);
    }

    private async Task<RegistroRevisao?> EncaminharFalhaDeAnaliseAsync(
        Entrega entrega,
        Exception erro,
        CancellationToken token)
    {
        if (erro is not FalhaAnaliseException || entrega.Estado != EstadoEntrega.Falhou)
        {
            return null;
        }

        if (entrega.Tipo != TipoEntrega.Analise || entrega.RevisaoId is not int revisaoId)
        {
            return null;
        }

        RegistroRevisao? registro = await revisoes.ObterAsync(revisaoId, token);
        if (registro is null)
        {
            return null;
        }

        return RevisaoManual.Encaminhar(registro, entrega, DateTimeOffset.UtcNow);
    }
}
