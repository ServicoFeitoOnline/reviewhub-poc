using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;
using ReviewHub.Servicos.Local;

namespace ReviewHub.Servicos;

public sealed class ServicoRevisoes(
    IServicoSessao sessao,
    IServicoPermissoes permissoes,
    IRepositorioContas contas,
    IRepositorioProjetos projetos,
    IRepositorioRevisoes revisoes,
    IRepositorioEntregas entregas) : IServicoRevisoes
{
    public async Task<int> CriarAsync(NovaRevisaoDTO entrada, CancellationToken token)
    {
        Conta usuario = sessao.Atual;
        if (!permissoes.PodeSerAutor(usuario, entrada.ProjetoId))
        {
            throw new AcessoNegadoException();
        }

        Projeto? projeto = await projetos.ObterComRegrasAsync(entrada.ProjetoId, token);
        if (projeto is null || !projeto.Local)
        {
            throw new RegraNegocioException("Neste projeto os PRs chegam pela integração.");
        }

        AutorRevisao autor = await ObterAutorDaBranchAsync(usuario, projeto.Id, entrada.Branch, token);
        HashSet<string> regrasAtivas = [];

        foreach (RegraProjeto regra in projeto.Regras)
        {
            if (regra.Ativa)
            {
                regrasAtivas.Add(regra.Codigo);
            }
        }

        int id = await revisoes.ProximoIdAsync(token);
        Revisao revisao = RevisoesLocais.Criar(
            id,
            projeto.Id,
            entrada.Branch,
            entrada.Titulo,
            autor,
            regrasAtivas,
            DateTimeOffset.UtcNow);

        await revisoes.SalvarAsync(new RegistroRevisao(revisao), token);
        return id;
    }

    private async Task<AutorRevisao> ObterAutorDaBranchAsync(
        Conta usuario,
        string projetoId,
        string nomeBranch,
        CancellationToken token)
    {
        BranchRevisao? branch = RevisoesLocais.Branches.FirstOrDefault(item => item.Branch == nomeBranch);
        if (branch is null)
        {
            throw new RegraNegocioException("Selecione uma branch válida.");
        }

        Conta? autor = await contas.ObterAsync(branch.AutorId, token);
        if (autor is null || !permissoes.PodeSerAutor(autor, projetoId))
        {
            throw new AcessoNegadoException();
        }

        if (usuario.Id != autor.Id && !permissoes.PodeAdministrar(usuario, projetoId))
        {
            throw new AcessoNegadoException();
        }

        return permissoes.ObterAutor(autor, projetoId);
    }

    public async Task DecidirAsync(int id, DecisaoRevisaoDTO entrada, CancellationToken token)
    {
        Conta usuario = sessao.Atual;
        RegistroRevisao? registro = await revisoes.ObterAsync(id, token);

        if (registro is null || !permissoes.PodeConsultar(usuario, registro.Revisao))
        {
            throw new NaoEncontradoException();
        }

        if (!permissoes.PodeSerAutor(usuario, registro.Revisao.ProjetoId))
        {
            throw new AcessoNegadoException();
        }

        Revisao atual = registro.Revisao;
        if (registro.Versao != entrada.Versao || atual.Sha != entrada.Sha)
        {
            throw new DadosDesatualizadosException();
        }

        AutorRevisao responsavel = permissoes.ObterAutor(usuario, atual.ProjetoId);
        Revisao nova = FluxoRevisao.Aplicar(
            atual,
            responsavel,
            entrada.Acao,
            entrada.VerificacaoId,
            entrada.Motivo,
            DateTimeOffset.UtcNow);

        List<Entrega> pendentes = [];

        if (entrada.Acao == AcaoRevisao.Ignorar)
        {
            Projeto projeto = await projetos.ObterAsync(atual.ProjetoId, token)
                ?? throw new NaoEncontradoException();

            Verificacao aviso = nova.Verificacoes.Single(item => item.Id == entrada.VerificacaoId);
            pendentes.Add(RegistrarAvisoIgnorado(projeto, nova, aviso, usuario));
        }

        if (nova.IdExterno.HasValue && SituacaoRevisao.MudouEstado(atual, nova))
        {
            // Registra a mudança sem criar trabalho para envio posterior ao provedor.
            Entrega status = FabricaEntregas.ParaRevisao(nova, TipoEntrega.Status);
            status.Estado = EstadoEntrega.Local;
            pendentes.Add(status);
        }

        RegistroRevisao atualizado = FluxoRevisao.AtualizarRegistro(registro, nova);
        if (pendentes.Count == 0)
        {
            await revisoes.SalvarAsync(atualizado, token);
            return;
        }

        // A decisão e as notificações precisam ser gravadas na mesma transação.
        await entregas.SalvarComRevisaoAsync(atualizado, pendentes, token);
    }

    private static Entrega RegistrarAvisoIgnorado(
        Projeto projeto,
        Revisao revisao,
        Verificacao aviso,
        Conta usuario)
    {
        int numero = revisao.IdExterno ?? revisao.Id;
        string assunto = $"{usuario.Nome} ignorou o aviso {aviso.Regra} no PR #{numero}.";

        EventoRevisao evento = new(
            revisao.AtualizadoEm,
            FluxoRevisao.AutorSistema,
            $"{assunto} Envio de e-mail ao líder técnico · Aguarda implementação.",
            TipoEvento.Email);

        revisao.Historico.Add(evento);

        string mensagem = string.Join("\n",
            $"{projeto.Nome} · {revisao.Titulo}",
            assunto,
            $"Commit {revisao.Sha}",
            aviso.Titulo,
            aviso.Motivo ?? "Sem motivo informado.",
            revisao.Url);

        return new Entrega
        {
            Tipo = TipoEntrega.Email,
            ProjetoId = projeto.Id,
            RevisaoId = revisao.Id,
            IdExterno = revisao.IdExterno,
            Sha = revisao.Sha,
            Destinatario = projeto.EmailResponsavel,
            Mensagem = mensagem,
            Estado = EstadoEntrega.Local
        };
    }
}
