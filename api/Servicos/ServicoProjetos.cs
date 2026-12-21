using ReviewHub.Dominio;
using ReviewHub.DTOs;
using ReviewHub.Repositorios.Interfaces;
using ReviewHub.Servicos.Interfaces;
using ReviewHub.Validacoes;

namespace ReviewHub.Servicos;

public sealed class ServicoProjetos(
    IServicoSessao sessao,
    IServicoPermissoes permissoes,
    IRepositorioProjetos projetos) : IServicoProjetos
{
    public async Task SalvarAsync(EdicaoProjetoDTO dados, CancellationToken token)
    {
        sessao.ExigirAdministradorGlobal();

        string id = Validacao.Obrigatorio(dados.Id, "o identificador");
        string repositorio = Validacao.Obrigatorio(dados.Repositorio, "o repositório");
        ValidarOrigem(id, dados.Plataforma, repositorio);

        string nome = Validacao.Obrigatorio(dados.Nome, "o nome");
        string tecnologia = Validacao.Obrigatorio(dados.Tecnologia, "a tecnologia");
        string pipeline = Validacao.Obrigatorio(dados.Pipeline, "a pipeline");
        string emailResponsavel = Validacao.Email(dados.EmailResponsavel);

        Projeto? projeto = await projetos.ObterAsync(id, token);

        if (projeto is null)
        {
            if (dados.Versao is not null)
            {
                throw new DadosDesatualizadosException();
            }

            if (await projetos.ExisteRepositorioAsync(dados.Plataforma, repositorio, token))
            {
                throw new RegraNegocioException("Já existe um projeto para esse repositório.");
            }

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

            await projetos.InserirAsync(projeto, token);
            return;
        }

        if (dados.Versao is null)
        {
            throw new RegraNegocioException("Este identificador já está em uso.");
        }

        if (dados.Versao != projeto.Versao)
        {
            throw new DadosDesatualizadosException();
        }

        if (projeto.Plataforma != dados.Plataforma || projeto.Repositorio != repositorio)
        {
            throw new RegraNegocioException("Cadastre um novo projeto para usar outro repositório.");
        }

        projeto.Nome = nome;
        projeto.EmailResponsavel = emailResponsavel;
        projeto.Pipeline = pipeline;
        projeto.Tecnologia = tecnologia;

        await projetos.AtualizarAsync(projeto, token);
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

    private static void ValidarOrigem(string id, string plataforma, string repositorio)
    {
        if (!Validacao.IdentificadorProjeto().IsMatch(id))
        {
            throw new RegraNegocioException("Use letras minúsculas, números e hífens no identificador.");
        }

        bool plataformaValida = plataforma is "GitLab" or "Bitbucket";
        bool caminhoValido = Validacao.CaminhoRepositorio().IsMatch(repositorio);
        bool temSubgrupo = repositorio.IndexOf('/') != repositorio.LastIndexOf('/');
        bool bitbucketComSubgrupo = plataforma == "Bitbucket" && temSubgrupo;

        if (!plataformaValida || !caminhoValido || bitbucketComSubgrupo)
        {
            throw new RegraNegocioException(
                "Informe a plataforma e o caminho do repositório, como equipe/projeto.");
        }
    }
}
