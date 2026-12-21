using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoConexoes(
    IServicoSessao sessao,
    IServicoPermissoes permissoes,
    IRepositorioProjetos projetos,
    IIntegracaoGit git,
    IRevisorCodigo revisor,
    IServicoEmail email,
    IServicoPipeline pipeline) : IServicoConexoes
{
    private static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(10);

    public async Task<IReadOnlyList<ResultadoConexaoDTO>> TestarAsync(string projetoId, CancellationToken token)
    {
        if (!permissoes.PodeAdministrar(sessao.Atual, projetoId)) throw new AcessoNegadoException();

        Projeto projeto = await projetos.ObterAsync(projetoId, token) ?? throw new NaoEncontradoException();
        if (projeto.Local)
            throw new RegraNegocioException("Os projetos locais não usam conexões externas.");

        AlvoRepositorio alvo = new(projeto);
        ResultadoConexaoDTO[] testes = await Task.WhenAll(
            VerificarAsync(projeto.Plataforma, git.Configurada(alvo),
                prazo => git.TestarConexaoAsync(alvo, prazo),
                "Leitura do repositório confirmada.", "Verifique a URL, o token e o acesso ao repositório.", token),
            VerificarAsync("OpenAI", revisor.Configurado, revisor.TestarConexaoAsync,
                "Modelo consultado sem gerar texto.", "Verifique a chave e o acesso ao modelo.", token),
            VerificarAsync("SMTP", email.Configurado, email.TestarConexaoAsync,
                "Conexão estabelecida sem enviar e-mail.", "Verifique o servidor, a porta e as credenciais.", token));

        // A CI inicia a comunicação. Ter uma chave não comprova a entrega de resultados.
        bool chaveConfigurada = pipeline.ChaveConfigurada(projetoId);
        ResultadoConexaoDTO ci = new("Chave da CI", chaveConfigurada, chaveConfigurada
            ? "Configurada. Execute a pipeline para confirmar o recebimento dos resultados."
            : "Configure a chave do projeto no servidor.");
        return [.. testes, ci];
    }

    private static async Task<ResultadoConexaoDTO> VerificarAsync(
        string nome, bool configurada, Func<CancellationToken, Task> testar,
        string sucesso, string falha, CancellationToken token)
    {
        if (!configurada) return new ResultadoConexaoDTO(nome, false, "Configuração ausente ou incompleta.");

        using CancellationTokenSource prazo = CancellationTokenSource.CreateLinkedTokenSource(token);
        prazo.CancelAfter(TempoLimite);
        try
        {
            await testar(prazo.Token);
            return new ResultadoConexaoDTO(nome, true, sucesso);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return new ResultadoConexaoDTO(nome, false, "Tempo de conexão esgotado.");
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            // O retorno do provedor pode incluir credenciais ou dados do repositório.
            return new ResultadoConexaoDTO(nome, false, falha);
        }
    }
}
