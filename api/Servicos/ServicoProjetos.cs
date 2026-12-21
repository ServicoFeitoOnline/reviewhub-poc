using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;
using ReviewHub.Validacoes;

namespace ReviewHub.Servicos;

public sealed class ServicoProjetos(
    IServicoSessao sessao,
    IServicoPermissoes permissoes,
    IRepositorioProjetos projetos,
    IConfiguration configuracao) : IServicoProjetos
{
    public async Task SalvarAsync(EdicaoProjetoDTO dados, CancellationToken token)
    {
        sessao.ExigirAdministradorGlobal();

        string id = Validacao.Obrigatorio(dados.Id, "o identificador");
        if (!Validacao.IdentificadorProjeto().IsMatch(id))
        {
            throw new RegraNegocioException("Use letras minúsculas, números e hífens no identificador.");
        }

        string? servidor = configuracao[$"Integrations:Projects:{id}:BaseUrl"];
        string repositorio = EnderecoRepositorio.ObterCaminho(dados.Plataforma, dados.Repositorio, servidor);

        string nome = Validacao.Obrigatorio(dados.Nome, "o nome");
        string tecnologia = Validacao.Obrigatorio(dados.Tecnologia, "a tecnologia");
        string pipeline = Validacao.Obrigatorio(dados.Pipeline, "a pipeline");
        string emailResponsavel = Validacao.Email(dados.EmailResponsavel);

        Projeto? projeto = await projetos.ObterAsync(id, token);

        if (projeto is null && dados.Versao is not null)
        {
            throw new DadosDesatualizadosException();
        }

        if (projeto is not null && dados.Versao is null)
        {
            throw new RegraNegocioException("Este identificador já está em uso.");
        }

        if (projeto?.Versao != dados.Versao)
        {
            throw new DadosDesatualizadosException();
        }

        bool novoVinculo = string.IsNullOrEmpty(projeto?.Repositorio) && repositorio.Length > 0;
        if (novoVinculo && await projetos.ExisteRepositorioAsync(dados.Plataforma, repositorio, token))
        {
            throw new RegraNegocioException("Já existe um projeto para esse repositório.");
        }

        if (projeto is null)
        {
            projeto = new Projeto
            {
                Id = id,
                Nome = nome,
                Tecnologia = tecnologia,
                Pipeline = pipeline,
                Plataforma = dados.Plataforma,
                Repositorio = repositorio,
                EmailResponsavel = emailResponsavel,
                Regras = CatalogoRegras.ParaProjeto(id)
            };

            ConfigurarMonitoramento(projeto, dados, novoVinculo);
            await projetos.InserirAsync(projeto, token);
            return;
        }

        bool mudouOrigem = projeto.Plataforma != dados.Plataforma || projeto.Repositorio != repositorio;
        if (mudouOrigem && (projeto.Local || projeto.Repositorio.Length > 0))
        {
            throw new RegraNegocioException("Cadastre um novo projeto para usar outro repositório.");
        }

        projeto.Nome = nome;
        projeto.EmailResponsavel = emailResponsavel;
        projeto.Pipeline = pipeline;
        projeto.Tecnologia = tecnologia;
        projeto.Plataforma = dados.Plataforma;
        projeto.Repositorio = repositorio;
        ConfigurarMonitoramento(projeto, dados, novoVinculo);

        await projetos.AtualizarAsync(projeto, token);
    }

    private static void ConfigurarMonitoramento(Projeto projeto, EdicaoProjetoDTO dados, bool novoVinculo)
    {
        bool vinculado = !projeto.Local && projeto.Repositorio.Length > 0;
        bool gitLab = vinculado && projeto.Plataforma == "GitLab";
        if (!gitLab && (dados.ComentarNoGitLab == true || dados.AprovarNoGitLab == true))
        {
            throw new RegraNegocioException("Vincule um repositório GitLab antes de ativar o robô.");
        }

        projeto.MonitoramentoAtivo = vinculado && (dados.MonitoramentoAtivo ?? (novoVinculo || projeto.MonitoramentoAtivo));
        projeto.ComentarNoGitLab = gitLab && (dados.ComentarNoGitLab ?? projeto.ComentarNoGitLab);
        projeto.AprovarNoGitLab = gitLab && (dados.AprovarNoGitLab ?? projeto.AprovarNoGitLab);
    }

    public async Task SalvarRegraAsync(
        string id,
        string codigo,
        EdicaoRegraDTO dados,
        CancellationToken token)
    {
        if (!permissoes.PodeAdministrar(sessao.Atual, id))
        {
            throw new AcessoNegadoException();
        }

        Projeto projeto = await projetos.ObterComRegrasAsync(id, token)
            ?? throw new NaoEncontradoException();

        RegraProjeto regra = projeto.Regras.Find(item => item.Codigo == codigo)
            ?? throw new NaoEncontradoException();

        if (dados.Versao != projeto.Versao)
        {
            throw new DadosDesatualizadosException();
        }

        bool obrigatoria = codigo is CodigosRegra.Compilacao or CodigosRegra.Teste;
        if (obrigatoria && !dados.Ativa)
        {
            throw new RegraNegocioException("Compilação e testes são verificações obrigatórias.");
        }

        DefinicaoRegra definicao = CatalogoRegras.Obter(codigo);
        if (definicao.Origem == OrigemVerificacao.IA)
        {
            regra.Descricao = Validacao.Obrigatorio(dados.Descricao, "a instrução", Validacao.LimiteRegra);
            bool instrucaoPadrao = regra.Descricao == definicao.Descricao;

            if (dados.Ativa && CatalogoRegras.ExigeConfiguracao(codigo) && instrucaoPadrao)
            {
                throw new RegraNegocioException("Escreva a instrução do projeto antes de ativar a regra.");
            }
        }

        regra.Ativa = dados.Ativa;
        ValidarRegraDeIaAtiva(projeto);

        await projetos.AtualizarRegraAsync(projeto, regra, token);
    }

    private static void ValidarRegraDeIaAtiva(Projeto projeto)
    {
        foreach (RegraProjeto regra in projeto.Regras)
        {
            if (regra.Ativa && CatalogoRegras.Obter(regra.Codigo).Origem == OrigemVerificacao.IA)
            {
                return;
            }
        }

        throw new RegraNegocioException("Mantenha ao menos uma regra de IA ativa.");
    }
}
