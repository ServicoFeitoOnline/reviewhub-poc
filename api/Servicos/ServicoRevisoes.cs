using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Servicos;

public sealed class ServicoRevisoes(
    IServicoSessao sessao,
    IRepositorioContas contas,
    IRepositorioProjetos projetos,
    IRepositorioRevisoes revisoes,
    IRepositorioEntregas entregas) : IServicoRevisoes
{
    public async Task<int> CriarAsync(NovaRevisaoDTO entrada, CancellationToken token)
    {
        Conta usuario = sessao.Atual;
        if (usuario.Perfil == Perfil.Gestor || !usuario.TemAcesso(entrada.ProjetoId))
            throw new AcessoNegadoException();

        Projeto? projeto = await projetos.ObterComRegrasAsync(entrada.ProjetoId, token);
        if (projeto is not { Local: true })
            throw new RegraNegocioException("Neste projeto os PRs chegam pela integração.");

        BranchRevisao branch = RevisoesLocais.Branches.FirstOrDefault(b => b.Branch == entrada.Branch)
            ?? throw new RegraNegocioException("Selecione uma branch válida.");
        Conta? autor = await contas.ObterAsync(branch.AutorId, token);
        if (autor is null || !autor.TemAcesso(projeto.Id) || autor.Perfil == Perfil.Gestor ||
            (usuario.Perfil == Perfil.Solicitante && usuario.Id != autor.Id))
            throw new AcessoNegadoException();

        HashSet<string> regrasAtivas = projeto.Regras.Where(r => r.Ativa).Select(r => r.Codigo).ToHashSet();
        int id = await revisoes.ProximoIdAsync(token);
        Revisao revisao = RevisoesLocais.Criar(id, projeto.Id, entrada.Branch, entrada.Titulo,
            autor.Autor, regrasAtivas, DateTimeOffset.UtcNow);
        await revisoes.SalvarAsync(new RegistroRevisao(revisao), token);
        return id;
    }

    public async Task DecidirAsync(int id, DecisaoRevisaoDTO entrada, CancellationToken token)
    {
        Conta usuario = sessao.Atual;
        RegistroRevisao? registro = await revisoes.ObterAsync(id, token);
        if (registro is null || !usuario.PodeConsultar(registro.Revisao)) throw new NaoEncontradoException();
        if (usuario.Perfil == Perfil.Gestor) throw new AcessoNegadoException();

        Revisao atual = registro.Revisao;
        if (registro.Versao != entrada.Versao || atual.Sha != entrada.Sha) throw new DadosDesatualizadosException();
        if (!FluxoRevisao.AcoesDisponiveis(atual, usuario.Autor, entrada.VerificacaoId).Contains(entrada.Acao))
            throw new AcessoNegadoException();

        Revisao nova = FluxoRevisao.Aplicar(atual, usuario.Autor, entrada.Acao, entrada.VerificacaoId,
            entrada.Motivo, DateTimeOffset.UtcNow);

        List<Entrega> pendentes = [];
        if (entrada.Acao == AcaoRevisao.Ignorar)
        {
            Projeto projeto = await projetos.ObterAsync(registro.ProjetoId, token) ?? throw new NaoEncontradoException();
            Verificacao aviso = nova.Verificacoes.Single(v => v.Id == entrada.VerificacaoId);
            pendentes.Add(RegistrarAvisoIgnorado(projeto, nova, aviso, usuario));
        }

        if (nova.IdExterno.HasValue && atual.Estado != nova.Estado)
            pendentes.Add(Entrega.ParaRevisao(nova, TipoEntrega.Status));

        registro.Atualizar(nova);
        if (pendentes.Count == 0)
            await revisoes.SalvarAsync(registro, token);
        else
            await entregas.SalvarComRevisaoAsync(registro, pendentes, token);
    }

    private static Entrega RegistrarAvisoIgnorado(Projeto projeto, Revisao revisao, Verificacao aviso, Conta usuario)
    {
        string assunto = $"{usuario.Nome} ignorou o aviso {aviso.Regra} no PR #{revisao.Id}.";
        string mensagem = $"{projeto.Nome} · {revisao.Titulo}\n{assunto}\nCommit {revisao.Sha}\n{aviso.Titulo}\n" +
            $"{aviso.Motivo ?? "Sem motivo informado."}\n{revisao.Url}";
        revisao.Historico.Add(new EventoRevisao(revisao.AtualizadoEm, FluxoRevisao.AutorSistema,
            $"E-mail ao líder técnico registrado. {assunto}", TipoEvento.Email));
        return new Entrega
        {
            Tipo = TipoEntrega.Email, ProjetoId = projeto.Id, RevisaoId = revisao.Id, Sha = revisao.Sha,
            Destinatario = projeto.EmailResponsavel, Mensagem = mensagem,
            Estado = projeto.Local ? EstadoEntrega.Local : EstadoEntrega.Aguardando
        };
    }
}
