# ReviewHub

O ReviewHub reúne revisões de pull requests (PRs), regras e pedidos de exceção por projeto. A versão atual roda em **localhost** e salva os dados no PostgreSQL. Os PRs da carga inicial permitem testar o fluxo completo de decisão com resultados de CI e IA preparados localmente.

**Aguarda implementação** identifica as atividades externas pendentes. O ReviewHub não grava credenciais de integração nem envia e-mails. Também não se comunica com a OpenAI, o GitLab, o Bitbucket ou as pipelines. Webhooks, importação de PRs, testes de conexão e ações do robô estão pendentes. Nenhuma decisão local altera um repositório real.

## Iniciar no Mac

Com [Homebrew](https://brew.sh/) e o [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) instalados, abra o Terminal.

```sh
brew install node@24 postgresql@17
git clone https://github.com/ServicoFeitoOnline/reviewhub-poc.git
cd reviewhub-poc
bash run-local.sh
```

Abra [localhost:5080](http://localhost:5080/). O comando `bash run-local.sh` prepara um PostgreSQL exclusivo do ReviewHub, compila a interface e inicia a API. Para abrir novamente, execute só esse comando dentro da pasta. Veja [detalhes no guia do Mac](docs/mac.md).

## Windows ou PostgreSQL já instalado

Use o SDK .NET 10 e o Node.js 24 com npm. Crie um banco vazio, por exemplo `reviewhub_local`, com uma conta que possa criar tabelas e sequências nesse banco. Configure `ConnectionStrings:ReviewHub` em **Gerenciar Segredos do Usuário** no projeto da API do Visual Studio. Substitua os valores de exemplo pelos dados do seu banco.

```json
{
  "ConnectionStrings": {
    "ReviewHub": "Host=127.0.0.1;Port=5432;Database=reviewhub_local;Username=SEU_USUARIO;Password=SUA_SENHA"
  }
}
```

Também é possível configurar a variável de ambiente `ConnectionStrings__ReviewHub`. Mantenha credenciais fora do Git. Na raiz do repositório, execute os comandos abaixo.

```sh
npm ci --prefix web
npm run build --prefix web
dotnet restore ReviewHub.sln --source https://api.nuget.org/v3/index.json
dotnet run --project api --no-restore
```

O perfil `ReviewHub` da [solução](ReviewHub.sln) atende em [localhost:5080](http://localhost:5080/). O primeiro acesso entra como Lucas Mendes. Use **Minha conta → Alternar conta** para testar os perfis. Selecione **Sair** para entrar com e-mail e senha de um usuário cadastrado.

Para desenvolver a interface com atualização automática, deixe a API em execução e rode `npm start --prefix web` em outro terminal. Abra [localhost:4200](http://localhost:4200/). Para atualizar a interface servida pela API, execute a compilação do Angular novamente.

## O que acontece com os dados

Na inicialização, a API aplica as [migrações SQL](api/Dados/Migracoes/). Em `Development` com `LocalAccess=true`, o primeiro uso de um banco vazio executa a [carga inicial](api/Dados/CargaInicial/local.sql) com 5 contas, 4 projetos, 40 regras e 16 PRs. Reiniciar preserva decisões, permissões e histórico. Cada computador usa seu próprio banco.

**Minha conta → Alternar conta** oferece apenas as contas da carga inicial. Use o ambiente local em um computador de desenvolvimento. A troca de conta dispensa senha.

## Convidar pessoas e definir acessos

1. Como **Lucas Mendes**, abra **Perfis de acesso → Novo usuário**. Informe nome e e-mail.
2. Em **Perfil por projeto**, marque cada projeto e escolha o perfil correspondente. Uma pessoa pode administrar a API e ser solicitante no portal. **Todos os projetos, inclusive novos** aplica um único perfil a todo o catálogo.
3. Salve e use **Copiar link**. Abra o convite em uma janela privativa no mesmo computador. Crie uma senha de 12 a 128 caracteres e entre com e-mail e senha. O convite vale por 24 horas e permite um único uso.
4. Se precisar de outro link, abra **Perfis de acesso → Editar** na conta desejada. **Gerar novo link de convite** invalida o anterior. Para quem já definiu a senha, **Gerar link de recuperação** cria um link de uso único válido por 1 hora.

O administrador global copia os links localmente. O envio por e-mail ainda aguarda implementação. A própria pessoa pode usar **Minha conta → Alterar minha senha**. A mudança encerra as sessões anteriores. Alterar o e-mail de uma conta com senha exige novo convite.

| Perfil | Permissões |
| --- | --- |
| Solicitante | Consulta os próprios PRs, responde aos avisos e pede exceções. |
| Gestão | Consulta PRs, histórico e indicadores dos projetos atribuídos. |
| Administrador de projeto | Consulta a equipe, gerencia regras e decide exceções de outras pessoas no projeto. |
| Administrador global | Tem perfil de administrador em **Todos os projetos, inclusive novos**. Cadastra projetos, usuários e vínculos. Somente outro administrador global pode editar seu acesso. |

## Cadastrar um projeto e vincular a equipe

Em **Projetos e integrações → Novo projeto**, informe os dados e, se desejar, a URL HTTPS do repositório sem credenciais. Também é possível salvar o projeto e preencher a URL depois. Abra **Configurar projeto** para revisar o cadastro.

| Aba | O que acontece nesta versão |
| --- | --- |
| Dados e repositório | Salva o vínculo local, a pipeline informada e as preferências de monitoramento. No GitLab, também registra as preferências de comentários e aprovação do robô. |
| Integração | Exibe **Aguarda implementação** nas funções que dependem de chaves ou provedores externos. |
| Equipe e acessos | Permite vincular usuários existentes, criar convites e conferir perfis, identidades do Git e convites pendentes. |

Salvar a URL registra o caminho no banco. O projeto continua sem PRs importados. Para preservar o histórico, cadastre um novo projeto quando precisar trocar de repositório. Veja [exemplos de URLs e formatos previstos para as integrações](docs/integracoes.md).

## Roteiro de apresentação

Use os projetos da carga inicial. Selecione **Minha conta → Alternar conta** ao mudar de perfil.

| Fluxo | Como apresentar |
| --- | --- |
| Aprovação automática | Abra o **#40** e confira as duas verificações concluídas. |
| Decisão do administrador | Em **Exceções**, abra o **#39** e confira a justificativa antes de aprovar ou recusar. |
| Pedido de exceção | Com **Ana Martins**, abra o **#42** e solicite uma exceção. Volte à conta de **Lucas Mendes** para decidir. |
| Teste ausente | Como **Bruno Costa**, abra o **#41**. Revise a correção ou ignore o aviso. Consulte o histórico local. O sistema não envia e-mail. |
| Nova revisão | Selecione **Nova revisão** e escolha a branch `feat/resumo-do-pedido` para aprovação, `feat/desconto-progressivo` para bloqueio de arquitetura ou `refactor/remover-legado` para revisão humana. |

## Desenvolvimento e testes

A aplicação usa ASP.NET Core 10, Angular 21 e PostgreSQL 17. A API segue o fluxo [Controllers](api/Controllers/) → [Serviços](api/Servicos/) → [Repositórios](api/Repositorios/). Cada consulta declara seu próprio SQL e usa Dapper com Npgsql. Consulte o [guia de manutenção](docs/manutencao.md) para localizar o código e conhecer os padrões.

Na raiz do projeto, execute `dotnet test ReviewHub.sln` para os [testes xUnit](Tests/ReviewHub.Tests/) e `npm run check --prefix web` para verificar o Angular após instalar as dependências.

## Apresentação e POC offline no Mac

Abra o [PDF da apresentação](Code%20Review%20Automatizado.pdf) no app **Pré-Visualização** e escolha **Visualizar → Apresentação de Slides**. O [ReviewHub.html](ReviewHub.html) contém a POC original e funciona offline, separada da aplicação com PostgreSQL. Para restaurar essa POC com os formulários fechados, pressione **Option + Shift + R** no Mac ou **Alt + Shift + R** no Windows.

## Executar só a POC original

Com o Node.js instalado, execute na raiz do repositório

```sh
node poc/serve.mjs
```

Abra [http://127.0.0.1:4173/](http://127.0.0.1:4173/). Para usar outra porta, execute `node poc/serve.mjs 4174`. Para encerrar, pressione **Control + C** no terminal.

O servidor usa apenas módulos nativos do Node.js e lê os arquivos de `poc/`. O HTML portátil é uma cópia independente. Alterações no código-fonte não atualizam essa cópia automaticamente.
