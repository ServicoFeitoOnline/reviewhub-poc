using ReviewHub.Dominio;
using ReviewHub.DTOs;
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
        List<string> projetosDaEquipe = [];
        List<string> projetosDoAutor = [];
        List<string> projetosAdministrados = [];

        foreach (Projeto projeto in projetosPermitidos)
        {
            Perfil? perfil = permissoes.ObterPerfil(usuario, projeto.Id);
            if (perfil is null)
            {
                continue;
            }

            projetosPainel.Add(MontarProjeto(projeto, perfil.Value));
            if (perfil == Perfil.Solicitante)
            {
                projetosDoAutor.Add(projeto.Id);
                continue;
            }

            projetosDaEquipe.Add(projeto.Id);
            if (perfil == Perfil.Administrador)
            {
                projetosAdministrados.Add(projeto.Id);
            }
        }

        List<RegistroRevisao> registros = await revisoes.ListarAsync(
            projetosDaEquipe.ToArray(),
            projetosDoAutor.ToArray(),
            usuario.Id,
            token);
        Dictionary<string, Conta> contasPorId = await contas.ListarPorIdAsync(token);
        List<RevisaoPainelDTO> revisoesPainel = [];

        foreach (RegistroRevisao registro in registros.OrderByDescending(item => item.Revisao.AtualizadoEm))
        {
            if (permissoes.PodeConsultar(usuario, registro.Revisao))
            {
                revisoesPainel.Add(MontarRevisao(registro, contasPorId));
            }
        }

        return new DadosPainelDTO(
            Usuario: usuarioPainel,
            Projetos: projetosPainel,
            Revisoes: revisoesPainel,
            Contas: ListarContas(contasPorId.Values, projetosPainel, administradorGlobal),
            Branches: ListarBranches(contasPorId, projetosPainel),
            Entregas: await ListarEntregasAsync(projetosAdministrados.ToArray(), token));
    }

    private List<ContaPainelDTO> ListarContas(
        IEnumerable<Conta> cadastradas,
        IReadOnlyList<ProjetoPainelDTO> projetosPainel,
        bool administradorGlobal)
    {
        Conta usuario = sessao.Atual;
        List<ContaPainelDTO> visiveis = [];

        foreach (Conta conta in cadastradas.OrderBy(item => item.Nome))
        {
            bool propriaConta = conta.Id == usuario.Id;
            if (!administradorGlobal && !conta.Ativo)
            {
                continue;
            }

            bool exibirGitLab = administradorGlobal;
            bool exibirBitbucket = administradorGlobal;
            Dictionary<string, Perfil> perfisVisiveis = [];
            foreach (ProjetoPainelDTO projeto in projetosPainel)
            {
                if (!PodeListarConta(conta, projeto, propriaConta))
                {
                    continue;
                }

                if (projeto.PodeAdministrar)
                {
                    exibirGitLab |= projeto.Plataforma == "GitLab";
                    exibirBitbucket |= projeto.Plataforma == "Bitbucket";
                }

                // O administrador global também edita vínculos de contas inativas.
                perfisVisiveis[projeto.Id] = conta.PerfilPorProjeto.GetValueOrDefault(projeto.Id, conta.Perfil);
            }

            if (!administradorGlobal && !propriaConta && perfisVisiveis.Count == 0)
            {
                continue;
            }

            Perfil perfil = administradorGlobal || propriaConta ? conta.Perfil : perfisVisiveis.Values.First();
            ContaPainelDTO dados = new(
                Id: conta.Id,
                Nome: conta.Nome,
                Perfil: perfil,
                Ativo: conta.Ativo,
                TodosProjetos: conta.TodosProjetos && usuario.TodosProjetos,
                ProjetosIds: perfisVisiveis.Keys.ToArray(),
                PerfilPorProjeto: perfisVisiveis,
                Email: administradorGlobal ? conta.Email : null,
                GitLab: exibirGitLab ? conta.GitLab : null,
                Bitbucket: exibirBitbucket ? conta.Bitbucket : null,
                Versao: administradorGlobal ? conta.Versao : null,
                Local: modo.Local && conta.Local,
                ConvitePendente: (exibirGitLab || exibirBitbucket) && !conta.Local && conta.SenhaHash is null);

            visiveis.Add(dados);
        }

        return visiveis;
    }

    private static bool PodeListarConta(Conta conta, ProjetoPainelDTO projeto, bool propriaConta)
    {
        if (projeto.Perfil == Perfil.Solicitante && !propriaConta)
        {
            return false;
        }

        return conta.TodosProjetos || conta.ProjetosIds.Contains(projeto.Id);
    }

    private IReadOnlyList<BranchPainelDTO> ListarBranches(
        Dictionary<string, Conta> contasPorId,
        IReadOnlyList<ProjetoPainelDTO> projetosPainel)
    {
        Conta usuario = sessao.Atual;
        if (!modo.Local)
        {
            return [];
        }

        List<BranchPainelDTO> disponiveis = [];

        foreach (BranchRevisao branch in RevisoesLocais.Branches)
        {
            if (!contasPorId.TryGetValue(branch.AutorId, out Conta? autor))
            {
                continue;
            }

            List<string> projetosDaBranch = [];
            foreach (ProjetoPainelDTO projeto in projetosPainel)
            {
                if (!projeto.Local || projeto.Perfil == Perfil.Gestor)
                {
                    continue;
                }

                if (!projeto.PodeAdministrar && branch.AutorId != usuario.Id)
                {
                    continue;
                }

                if (permissoes.PodeSerAutor(autor, projeto.Id))
                {
                    projetosDaBranch.Add(projeto.Id);
                }
            }

            if (projetosDaBranch.Count > 0)
            {
                disponiveis.Add(new BranchPainelDTO(
                    branch.Branch, branch.Titulo, branch.AutorId, autor.Nome, projetosDaBranch));
            }
        }

        return disponiveis;
    }

    private async Task<IReadOnlyList<EntregaPainelDTO>> ListarEntregasAsync(
        string[] projetosIds,
        CancellationToken token)
    {
        if (projetosIds.Length == 0)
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

    private ProjetoPainelDTO MontarProjeto(Projeto projeto, Perfil perfil)
    {
        bool podeAdministrar = perfil == Perfil.Administrador;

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
            Conexoes: null,
            Regras: regras,
            MonitoramentoAtivo: projeto.MonitoramentoAtivo,
            Perfil: perfil,
            ComentarNoGitLab: projeto.ComentarNoGitLab,
            AprovarNoGitLab: projeto.AprovarNoGitLab);
    }

    private RevisaoPainelDTO MontarRevisao(RegistroRevisao registro, Dictionary<string, Conta> contasPorId)
    {
        Revisao revisao = registro.Revisao;
        SituacaoRevisao situacao = SituacaoRevisao.Calcular(revisao);
        AutorRevisao usuario = permissoes.ObterAutor(sessao.Atual, revisao.ProjetoId);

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
        if (!permissoes.PodeSerAutor(sessao.Atual, revisao.ProjetoId))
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
