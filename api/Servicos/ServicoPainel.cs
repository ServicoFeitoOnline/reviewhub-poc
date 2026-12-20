using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Integracoes;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoPainel(
    IServicoSessao sessao,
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
        List<Projeto> permitidos = await projetos.ListarComRegrasAsync(Usuario, token);
        string[] projetosIds = permitidos.Select(projeto => projeto.Id).ToArray();
        string? autorId = Usuario.Perfil == Perfil.Solicitante ? Usuario.Id : null;
        List<RegistroRevisao> registros = await revisoes.ListarAsync(projetosIds, autorId, token);
        Dictionary<string, Conta> contasPorId = await contas.ListarPorIdAsync(token);

        return new DadosPainelDTO(
            Usuario: new UsuarioPainelDTO(
                Usuario.Id, Usuario.Nome, Usuario.Perfil, Usuario.AdministradorGlobal, Usuario.LeuAte),
            Projetos: permitidos.Select(MontarProjeto).ToArray(),
            Revisoes: registros.OrderByDescending(registro => registro.Revisao.AtualizadoEm)
                .Select(registro => MontarRevisao(registro, contasPorId)).ToArray(),
            Contas: contasPorId.Values.Where(conta => PodeListar(conta, projetosIds))
                .OrderBy(conta => conta.Nome).Select(conta => MontarConta(conta, projetosIds)).ToArray(),
            Branches: ListarBranches(contasPorId),
            Entregas: await ListarEntregasAsync(projetosIds, token));
    }

    private bool PodeListar(Conta conta, string[] projetosIds) =>
        conta.Id == Usuario.Id || Usuario.AdministradorGlobal ||
        (Usuario.Perfil != Perfil.Solicitante && conta.Ativo && projetosIds.Any(conta.TemAcesso));

    private ContaPainelDTO MontarConta(Conta conta, string[] projetosIds)
    {
        bool exibirCadastro = Usuario.AdministradorGlobal;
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
        bool podeAdministrar = Usuario.PodeAdministrar(projeto.Id);
        ConexoesPainelDTO? conexoes = null;
        if (podeAdministrar && !projeto.Local)
        {
            conexoes = new ConexoesPainelDTO(
                Repositorio: git.Configurada(projeto.Alvo),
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
        DefinicaoRegra definicao = regra.Definicao;
        return new RegraPainelDTO(regra.Codigo, definicao.Titulo, definicao.Origem.ToString(),
            definicao.Bloqueante, regra.Ativa, regra.Descricao);
    }

    private RevisaoPainelDTO MontarRevisao(RegistroRevisao registro, Dictionary<string, Conta> contasPorId)
    {
        Revisao revisao = registro.Revisao;
        IReadOnlyList<AcaoRevisao> Acoes(string? verificacaoId) => Usuario.Perfil == Perfil.Gestor
            ? [] : FluxoRevisao.AcoesDisponiveis(revisao, Usuario.Autor, verificacaoId);

        VerificacaoPainelDTO[] verificacoes = revisao.Verificacoes.Select(item => new VerificacaoPainelDTO(
            item.Id, item.Origem.ToString(), item.Nivel, item.Regra, item.Titulo, item.Detalhe,
            item.Arquivo, item.Linha, item.Sugestao, item.Resolucao, item.Motivo, item.Decisao,
            Acoes(item.Id))).ToArray();

        EventoPainelDTO[] historico = revisao.Historico.Select(evento => new EventoPainelDTO(
            evento.Em, evento.Autor, evento.Tipo, evento.Texto, evento.Acao,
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
            Estado: revisao.Estado,
            EstadoCi: revisao.EstadoCi,
            EstadoIa: revisao.EstadoIa,
            TemSolicitacao: revisao.TemSolicitacao,
            Versao: registro.Versao,
            Acoes: Acoes(null),
            Verificacoes: verificacoes,
            Historico: historico);
    }
}
