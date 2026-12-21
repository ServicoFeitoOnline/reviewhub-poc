using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;
using ReviewHub.Servicos.Local;

namespace ReviewHub.Servicos;

public sealed class ServicoPainel(
    IServicoSessao sessao,
    IServicoPermissoes permissoes,
    IRepositorioProjetos projetos,
    IRepositorioRevisoes revisoes,
    IRepositorioContas contas,
    IRepositorioEntregas entregas,
    IIntegracaoGit git,
    IRevisorCodigo revisor,
    IServicoPipeline pipeline,
    IServicoEmail email,
    ModoExecucao modo) : IServicoPainel
{
    private const int LimiteEntregasRecentes = 50;
    private Conta Usuario => sessao.Atual;

    public async Task<DadosPainelDTO> ObterAsync(CancellationToken token)
    {
        List<Projeto> permitidos = await projetos.ListarComRegrasAsync(Usuario.TodosProjetos, Usuario.ProjetosIds, token);
        string[] projetosIds = permitidos.Select(projeto => projeto.Id).ToArray();
        string? autorId = Usuario.Perfil == Perfil.Solicitante ? Usuario.Id : null;
        List<RegistroRevisao> registros = await revisoes.ListarAsync(projetosIds, autorId, token);
        Dictionary<string, Conta> contasPorId = await contas.ListarPorIdAsync(token);

        return new DadosPainelDTO(
            Usuario: new UsuarioPainelDTO(
                Usuario.Id, Usuario.Nome, Usuario.Perfil, permissoes.EhAdministradorGlobal(Usuario), Usuario.LeuAte),
            Projetos: permitidos.Select(MontarProjeto).ToArray(),
            Revisoes: registros.OrderByDescending(registro => registro.Revisao.AtualizadoEm)
                .Select(registro => MontarRevisao(registro, contasPorId)).ToArray(),
            Contas: contasPorId.Values.Where(conta => PodeListar(conta, projetosIds))
                .OrderBy(conta => conta.Nome).Select(conta => MontarConta(conta, projetosIds)).ToArray(),
            Branches: ListarBranches(contasPorId),
            Entregas: await ListarEntregasAsync(projetosIds, token));
    }

    private bool PodeListar(Conta conta, string[] projetosIds) =>
        conta.Id == Usuario.Id || permissoes.EhAdministradorGlobal(Usuario) ||
        (Usuario.Perfil != Perfil.Solicitante && projetosIds.Any(id => permissoes.TemAcesso(conta, id)));

    private ContaPainelDTO MontarConta(Conta conta, string[] projetosIds)
    {
        bool exibirCadastro = permissoes.EhAdministradorGlobal(Usuario);
        return new ContaPainelDTO(
            conta.Id, conta.Nome, conta.Perfil, conta.Ativo,
            TodosProjetos: conta.TodosProjetos && Usuario.TodosProjetos,
            ProjetosIds: projetosIds.Where(id => conta.TodosProjetos || conta.ProjetosIds.Contains(id)).ToArray(),
            Email: exibirCadastro ? conta.Email : null,
            GitLab: exibirCadastro ? conta.GitLab : null,
            Bitbucket: exibirCadastro ? conta.Bitbucket : null,
            Versao: exibirCadastro ? conta.Versao : null,
            Local: modo.Local && conta.SenhaHash is null);
    }

    private IReadOnlyList<BranchPainelDTO> ListarBranches(Dictionary<string, Conta> contasPorId)
    {
        if (!modo.Local || Usuario.Perfil == Perfil.Gestor) return [];

        List<BranchPainelDTO> disponiveis = [];
        foreach (BranchRevisao branch in RevisoesLocais.Branches)
        {
            if (Usuario.Perfil != Perfil.Administrador && branch.AutorId != Usuario.Id) continue;
            if (!contasPorId.TryGetValue(branch.AutorId, out Conta? autor)) continue;
            if (!autor.Ativo || autor.Perfil == Perfil.Gestor) continue;

            disponiveis.Add(new BranchPainelDTO(branch.Branch, branch.Titulo, branch.AutorId, autor.Nome));
        }
        return disponiveis;
    }

    private async Task<EntregaPainelDTO[]> ListarEntregasAsync(string[] projetosIds, CancellationToken token)
    {
        if (Usuario.Perfil != Perfil.Administrador) return [];

        List<Entrega> recentes = await entregas.ListarRecentesAsync(projetosIds, LimiteEntregasRecentes, token);
        return recentes.Select(entrega => new EntregaPainelDTO(
            entrega.Id, entrega.Tipo, entrega.Estado, entrega.ProjetoId, entrega.RevisaoId, entrega.IdExterno,
            entrega.Tentativas, entrega.Erro, DateTime.SpecifyKind(entrega.CriadaEmUtc, DateTimeKind.Utc))).ToArray();
    }

    private ProjetoPainelDTO MontarProjeto(Projeto projeto)
    {
        bool podeAdministrar = permissoes.PodeAdministrar(Usuario, projeto.Id);
        ConexoesPainelDTO? conexoes = null;
        if (podeAdministrar && !projeto.Local)
        {
            conexoes = new ConexoesPainelDTO(
                Repositorio: git.Configurada(new AlvoRepositorio(projeto)),
                Ia: revisor.Configurado,
                Pipeline: pipeline.ChaveConfigurada(projeto.Id),
                Email: email.Configurado);
        }

        return new ProjetoPainelDTO(
            Id: projeto.Id,
            Nome: projeto.Nome,
            Plataforma: projeto.Plataforma,
            Repositorio: projeto.Repositorio,
            Pipeline: projeto.Pipeline,
            Tecnologia: projeto.Tecnologia,
            Local: projeto.Local,
            Versao: projeto.Versao,
            PodeAdministrar: podeAdministrar,
            EmailResponsavel: podeAdministrar ? projeto.EmailResponsavel : null,
            Conexoes: conexoes,
            Regras: projeto.Regras.OrderBy(regra => regra.Codigo).Select(MontarRegra).ToArray());
    }

    private static RegraPainelDTO MontarRegra(RegraProjeto regra)
    {
        DefinicaoRegra definicao = CatalogoRegras.Obter(regra.Codigo);
        return new RegraPainelDTO(regra.Codigo, definicao.Titulo, definicao.Origem.ToString(),
            definicao.Bloqueante, regra.Ativa, regra.Descricao);
    }

    private RevisaoPainelDTO MontarRevisao(RegistroRevisao registro, Dictionary<string, Conta> contasPorId)
    {
        Revisao revisao = registro.Revisao;
        SituacaoRevisao situacao = SituacaoRevisao.Calcular(revisao);
        AutorRevisao usuario = permissoes.ObterAutor(Usuario);
        IReadOnlyList<AcaoRevisao> Acoes(string? verificacaoId) => Usuario.Perfil == Perfil.Gestor
            ? [] : FluxoRevisao.AcoesDisponiveis(revisao, usuario, verificacaoId);

        VerificacaoPainelDTO[] verificacoes = revisao.Verificacoes.Select(item => new VerificacaoPainelDTO(
            item.Id, item.Origem.ToString(), item.Nivel, item.Regra, item.Titulo, item.Detalhe,
            item.Arquivo, item.Linha, item.Sugestao, item.Resolucao, item.Motivo, item.Decisao,
            Acoes(item.Id), revisao.IdExterno is null ? VerificacoesLocais.Trecho(revisao, item) : item.Codigo)).ToArray();

        EventoPainelDTO[] historico = revisao.Historico.Select((evento, indice) => new EventoPainelDTO(
            evento.Em, evento.Autor, evento.Tipo, TextoDoEvento(revisao.Historico, indice), evento.Acao,
            NomeAutor: contasPorId.GetValueOrDefault(evento.Autor)?.Nome ?? "ReviewHub")).ToArray();

        return new RevisaoPainelDTO(
            Id: revisao.Id,
            ProjetoId: revisao.ProjetoId,
            AutorId: revisao.AutorId,
            NomeAutor: contasPorId[revisao.AutorId].Nome,
            Titulo: revisao.Titulo,
            Branch: revisao.Branch,
            Destino: revisao.Destino,
            Sha: revisao.Sha,
            AtualizadoEm: revisao.AtualizadoEm,
            IdExterno: revisao.IdExterno,
            Url: revisao.Url,
            Estado: situacao.Estado,
            EstadoCi: situacao.EstadoCi,
            EstadoIa: situacao.EstadoIa,
            TemSolicitacao: situacao.TemSolicitacao,
            Versao: registro.Versao,
            Acoes: Acoes(null),
            Verificacoes: verificacoes,
            Historico: historico,
            Encerrada: revisao.Encerrada);
    }

    // Versões anteriores chamavam toda aprovação de automática. Preserve o registro original.
    private static string TextoDoEvento(IReadOnlyList<EventoRevisao> historico, int indice)
    {
        EventoRevisao evento = historico[indice];
        const string prefixo = "PR aprovado automaticamente no commit ";
        if (indice == 0 || evento.Tipo != TipoEvento.Aprovacao ||
            !evento.Texto.StartsWith(prefixo, StringComparison.Ordinal))
        {
            return evento.Texto;
        }

        EventoRevisao anterior = historico[indice - 1];
        if (anterior.Em != evento.Em) return evento.Texto;

        string commit = evento.Texto[prefixo.Length..];
        return anterior.Acao switch
        {
            AcaoRevisao.Aceitar => $"PR aprovado após exceção aceita no commit {commit}",
            AcaoRevisao.Ignorar => $"PR aprovado após aviso ignorado no commit {commit}",
            _ => evento.Texto
        };
    }
}
