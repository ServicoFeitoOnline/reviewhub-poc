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

    public async Task<DadosPainelDTO> ObterAsync(CancellationToken token)
    {
        Conta usuario = sessao.Atual;
        bool administradorGlobal = permissoes.EhAdministradorGlobal(usuario);

        UsuarioPainelDTO usuarioPainel = new(
            usuario.Id,
            usuario.Nome,
            usuario.Perfil,
            administradorGlobal,
            usuario.LeuAte);

        List<Projeto> projetosPermitidos = await projetos.ListarComRegrasAsync(
            usuario.TodosProjetos,
            usuario.ProjetosIds,
            token);

        List<ProjetoPainelDTO> projetosPainel = [];
        List<string> idsPermitidos = [];

        foreach (Projeto projeto in projetosPermitidos)
        {
            projetosPainel.Add(MontarProjeto(projeto));
            idsPermitidos.Add(projeto.Id);
        }

        string[] projetosIds = idsPermitidos.ToArray();
        string? autorId = usuario.Perfil == Perfil.Solicitante ? usuario.Id : null;

        List<RegistroRevisao> registros = await revisoes.ListarAsync(projetosIds, autorId, token);
        Dictionary<string, Conta> contasPorId = await contas.ListarPorIdAsync(token);
        List<RevisaoPainelDTO> revisoesPainel = [];

        foreach (RegistroRevisao registro in registros.OrderByDescending(item => item.Revisao.AtualizadoEm))
        {
            revisoesPainel.Add(MontarRevisao(registro, contasPorId));
        }

        return new DadosPainelDTO(
            Usuario: usuarioPainel,
            Projetos: projetosPainel,
            Revisoes: revisoesPainel,
            Contas: ListarContas(contasPorId.Values, projetosIds, administradorGlobal),
            Branches: ListarBranches(contasPorId),
            Entregas: await ListarEntregasAsync(projetosIds, token));
    }

    private List<ContaPainelDTO> ListarContas(
        IEnumerable<Conta> cadastradas,
        string[] projetosIds,
        bool administradorGlobal)
    {
        Conta usuario = sessao.Atual;
        List<ContaPainelDTO> visiveis = [];

        foreach (Conta conta in cadastradas.OrderBy(item => item.Nome))
        {
            if (!PodeListarConta(conta, projetosIds, administradorGlobal))
            {
                continue;
            }

            List<string> projetosDaConta = [];
            foreach (string projetoId in projetosIds)
            {
                if (conta.TodosProjetos || conta.ProjetosIds.Contains(projetoId))
                {
                    projetosDaConta.Add(projetoId);
                }
            }

            ContaPainelDTO dados = new(
                Id: conta.Id,
                Nome: conta.Nome,
                Perfil: conta.Perfil,
                Ativo: conta.Ativo,
                TodosProjetos: conta.TodosProjetos && usuario.TodosProjetos,
                ProjetosIds: projetosDaConta,
                Email: administradorGlobal ? conta.Email : null,
                GitLab: administradorGlobal ? conta.GitLab : null,
                Bitbucket: administradorGlobal ? conta.Bitbucket : null,
                Versao: administradorGlobal ? conta.Versao : null,
                Local: modo.Local && conta.SenhaHash is null);

            visiveis.Add(dados);
        }

        return visiveis;
    }

    private bool PodeListarConta(Conta conta, string[] projetosIds, bool administradorGlobal)
    {
        Conta usuario = sessao.Atual;
        if (administradorGlobal || conta.Id == usuario.Id)
        {
            return true;
        }

        if (usuario.Perfil == Perfil.Solicitante)
        {
            return false;
        }

        foreach (string projetoId in projetosIds)
        {
            if (permissoes.TemAcesso(conta, projetoId))
            {
                return true;
            }
        }

        return false;
    }

    private IReadOnlyList<BranchPainelDTO> ListarBranches(Dictionary<string, Conta> contasPorId)
    {
        Conta usuario = sessao.Atual;
        if (!modo.Local || usuario.Perfil == Perfil.Gestor)
        {
            return [];
        }

        List<BranchPainelDTO> disponiveis = [];

        foreach (BranchRevisao branch in RevisoesLocais.Branches)
        {
            if (usuario.Perfil != Perfil.Administrador && branch.AutorId != usuario.Id)
            {
                continue;
            }

            if (!contasPorId.TryGetValue(branch.AutorId, out Conta? autor))
            {
                continue;
            }

            if (!autor.Ativo || autor.Perfil == Perfil.Gestor)
            {
                continue;
            }

            disponiveis.Add(new BranchPainelDTO(branch.Branch, branch.Titulo, branch.AutorId, autor.Nome));
        }

        return disponiveis;
    }

    private async Task<IReadOnlyList<EntregaPainelDTO>> ListarEntregasAsync(
        string[] projetosIds,
        CancellationToken token)
    {
        if (sessao.Atual.Perfil != Perfil.Administrador)
        {
            return [];
        }

        List<Entrega> recentes = await entregas.ListarRecentesAsync(projetosIds, LimiteEntregasRecentes, token);
        List<EntregaPainelDTO> entregasPainel = [];

        foreach (Entrega entrega in recentes)
        {
            EntregaPainelDTO dados = new(
                Id: entrega.Id,
                Tipo: entrega.Tipo,
                Estado: entrega.Estado,
                ProjetoId: entrega.ProjetoId,
                RevisaoId: entrega.RevisaoId,
                IdExterno: entrega.IdExterno,
                Tentativas: entrega.Tentativas,
                Erro: entrega.Erro,
                CriadaEmUtc: DateTime.SpecifyKind(entrega.CriadaEmUtc, DateTimeKind.Utc));

            entregasPainel.Add(dados);
        }

        return entregasPainel;
    }

    private ProjetoPainelDTO MontarProjeto(Projeto projeto)
    {
        bool podeAdministrar = permissoes.PodeAdministrar(sessao.Atual, projeto.Id);
        ConexoesPainelDTO? conexoes = null;

        if (podeAdministrar && !projeto.Local)
        {
            conexoes = new ConexoesPainelDTO(
                Repositorio: git.Configurada(new AlvoRepositorio(projeto)),
                Ia: revisor.Configurado,
                Pipeline: pipeline.ChaveConfigurada(projeto.Id),
                Email: email.Configurado);
        }

        List<RegraPainelDTO> regras = [];

        foreach (RegraProjeto regra in projeto.Regras.OrderBy(item => item.Codigo))
        {
            DefinicaoRegra definicao = CatalogoRegras.Obter(regra.Codigo);
            RegraPainelDTO dados = new(
                Codigo: regra.Codigo,
                Titulo: definicao.Titulo,
                Origem: definicao.Origem.ToString(),
                Bloqueante: definicao.Bloqueante,
                Ativa: regra.Ativa,
                Descricao: regra.Descricao);

            regras.Add(dados);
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
            Regras: regras);
    }

    private RevisaoPainelDTO MontarRevisao(RegistroRevisao registro, Dictionary<string, Conta> contasPorId)
    {
        Revisao revisao = registro.Revisao;
        SituacaoRevisao situacao = SituacaoRevisao.Calcular(revisao);
        AutorRevisao usuario = permissoes.ObterAutor(sessao.Atual);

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
            Acoes: ListarAcoes(revisao, usuario),
            Verificacoes: MontarVerificacoes(revisao, usuario),
            Historico: MontarHistorico(revisao.Historico, contasPorId),
            Encerrada: revisao.Encerrada);
    }

    private IReadOnlyList<AcaoRevisao> ListarAcoes(
        Revisao revisao,
        AutorRevisao usuario,
        string? verificacaoId = null)
    {
        if (sessao.Atual.Perfil == Perfil.Gestor)
        {
            return [];
        }

        return FluxoRevisao.AcoesDisponiveis(revisao, usuario, verificacaoId);
    }

    private List<VerificacaoPainelDTO> MontarVerificacoes(Revisao revisao, AutorRevisao usuario)
    {
        List<VerificacaoPainelDTO> verificacoes = [];

        foreach (Verificacao item in revisao.Verificacoes)
        {
            string? codigo = item.Codigo;
            if (revisao.IdExterno is null)
            {
                codigo = VerificacoesLocais.Trecho(revisao, item);
            }

            VerificacaoPainelDTO dados = new(
                Id: item.Id,
                Origem: item.Origem.ToString(),
                Nivel: item.Nivel,
                Regra: item.Regra,
                Titulo: item.Titulo,
                Detalhe: item.Detalhe,
                Arquivo: item.Arquivo,
                Linha: item.Linha,
                Sugestao: item.Sugestao,
                Resolucao: item.Resolucao,
                Motivo: item.Motivo,
                Decisao: item.Decisao,
                Acoes: ListarAcoes(revisao, usuario, item.Id),
                Codigo: codigo);

            verificacoes.Add(dados);
        }

        return verificacoes;
    }

    private static List<EventoPainelDTO> MontarHistorico(
        IReadOnlyList<EventoRevisao> historico,
        Dictionary<string, Conta> contasPorId)
    {
        List<EventoPainelDTO> eventos = [];

        for (int indice = 0; indice < historico.Count; indice++)
        {
            EventoRevisao evento = historico[indice];
            Conta? autor = contasPorId.GetValueOrDefault(evento.Autor);

            EventoPainelDTO dados = new(
                Em: evento.Em,
                Autor: evento.Autor,
                Tipo: evento.Tipo,
                Texto: TextoDoEvento(historico, indice),
                Acao: evento.Acao,
                NomeAutor: autor?.Nome ?? "ReviewHub");

            eventos.Add(dados);
        }

        return eventos;
    }

    // Versões anteriores chamavam toda aprovação de automática. Preserve o registro original.
    private static string TextoDoEvento(IReadOnlyList<EventoRevisao> historico, int indice)
    {
        const string prefixo = "PR aprovado automaticamente no commit ";
        EventoRevisao evento = historico[indice];

        if (indice == 0 ||
            evento.Tipo != TipoEvento.Aprovacao ||
            !evento.Texto.StartsWith(prefixo, StringComparison.Ordinal))
        {
            return evento.Texto;
        }

        EventoRevisao anterior = historico[indice - 1];

        if (anterior.Em != evento.Em)
        {
            return evento.Texto;
        }

        string commit = evento.Texto[prefixo.Length..];
        switch (anterior.Acao)
        {
            case AcaoRevisao.Aceitar:
                return $"PR aprovado após exceção aceita no commit {commit}";

            case AcaoRevisao.Ignorar:
                return $"PR aprovado após aviso ignorado no commit {commit}";

            default:
                return evento.Texto;
        }
    }
}
