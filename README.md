# ReviewHub

O ReviewHub centraliza revisões de pull requests, pedidos de exceção e decisões por projeto. A aplicação usa ASP.NET Core 10, Angular 21 e PostgreSQL 17. O servidor controla permissões, grava o histórico e publica o resultado de cada commit quando as integrações estão configuradas.

A API segue o fluxo [Controllers](api/Controllers/) → [Serviços](api/Servicos/) → [Repositórios](api/Repositorios/). Cada método de consulta declara o próprio SQL e usa Dapper com Npgsql. O [padrão dos repositórios](docs/manutencao.md#padrão-dos-repositórios) explica quando usar uma entidade ou um DTO e traz exemplos em português.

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

- A API aplica as [migrações SQL](api/Dados/Migracoes/) ao iniciar. Com `Development` e `LocalAccess=true`, a primeira execução em banco vazio roda a [carga SQL](api/Dados/CargaInicial/local.sql) com 5 contas, 4 projetos, 40 regras e 16 PRs. A API fornece os parâmetros ao SQL automaticamente. Não é preciso abrir o pgAdmin nem importar arquivos.
- Cada computador mantém seus próprios dados. Reiniciar preserva o histórico e as alterações locais. Para testar do início, aponte a API para outro banco vazio.
- As decisões, permissões e mudanças de regra ficam gravadas. Os quatro projetos iniciais usam um catálogo local de branches, resultados de CI e achados de revisão. Registrar uma correção nesses projetos cria uma nova revisão local.
- **Projetos e integrações** permite cadastrar outros repositórios. Os PRs integrados entram por webhook ou resultado de CI. Uma correção real chega por um novo commit no provedor.
- Em projetos locais, ignorar um aviso registra a notificação e o histórico sem enviar e-mail. Em projetos integrados, o serviço enfileira a mensagem para o responsável técnico e exibe o resultado da entrega.

## Perfis

| Perfil | Permissões |
| --- | --- |
| Solicitante | Consulta os próprios PRs, responde aos avisos e pede exceções. |
| Administrador de projeto | Consulta os PRs e gerencia regras, entregas e exceções dos projetos atribuídos. Não pode conceder exceção a si próprio. |
| Administrador global | Tem as ações do administrador em todos os projetos e gerencia usuários e repositórios. Outra conta administrativa deve alterar seu acesso. |
| Gestão | Consulta revisões, histórico e indicadores dos projetos atribuídos, sem mudar decisões. |

## Verificar alterações

Execute `dotnet test ReviewHub.sln` na raiz. Os [testes xUnit](Tests/ReviewHub.Tests/) usam serviços reais com repositórios e provedores em memória. Não precisam de PostgreSQL ou credenciais. Para verificar o Angular depois de instalar as dependências, execute `npm run check --prefix web`.

Para experimentar o fluxo de revisão humana no ambiente local, abra **Nova revisão**, selecione a branch `refactor/remover-legado` e crie o PR. Entre como Lucas para conferir a pendência em **Exceções**. A autora dessa branch é Ana.

## Preparar o piloto

1. Compile o Angular e execute `dotnet publish api/ReviewHub.csproj -c Release`. Hospede a saída em uma única instância com HTTPS, chaves de proteção persistentes e um banco PostgreSQL exclusivo para esse ambiente. Configure `ConnectionStrings__ReviewHub` pelo cofre de segredos.
2. Use `ASPNETCORE_ENVIRONMENT=Production` e `LocalAccess=false`. Injete `Bootstrap__Email` e `Bootstrap__Password` pelo cofre de segredos na primeira inicialização. A senha deve ter de 12 a 128 caracteres. Remova as duas variáveis depois que o primeiro administrador existir. A inicialização em produção cria somente esse administrador.
3. Cadastre o projeto, as contas da equipe e pelo menos um administrador que possa decidir pedidos de outros autores. Arquitetura e regra de negócio começam inativas em projetos integrados. Escreva as instruções do projeto antes de ativá-las. O aviso de ausência de testes já vem ativo. O login nativo com senha está disponível. O provedor corporativo de identidade ainda precisa ser definido.
4. Siga o [guia de integrações](docs/integracoes.md) para GitLab ou Bitbucket Cloud, pipeline, API da OpenAI e proteção da branch. Confira um PR de cada tipo em homologação.
5. Para e-mail, informe `Smtp__Host`, `Smtp__From` e `Smtp__Port`. O padrão é 587 com STARTTLS. A porta 465 usa TLS implícito. Informe também `Smtp__Username` e `Smtp__Password` quando o servidor exigir autenticação. Valide a entrega para uma caixa de homologação.

O status de commit informa a decisão ao provedor. O bloqueio de merge depende da configuração efetiva da branch e da etapa obrigatória na pipeline. Não use o perfil de desenvolvimento em um servidor compartilhado.

Consulte o [guia de manutenção](docs/manutencao.md) para localizar o código e verificar uma mudança.

## Apresentação e POC offline no Mac

1. Descompacte a pasta que contém o PDF e o HTML portátil.
2. Abra [Code Review Automatizado.pdf](Code%20Review%20Automatizado.pdf) no app **Pré-Visualização**. Para apresentar as 12 páginas, escolha **Visualizar > Apresentação de Slides**.
3. Abra **ReviewHub.html** no Safari ou no Chrome. Esse arquivo inclui a aplicação, as fontes e as imagens. Ele funciona offline, sem instalar Node.js.

## Roteiro de apresentação

A conta inicial é a de **Lucas Mendes**, administrador. Use o avatar no canto superior direito e selecione **Alternar conta**. O PR permanece aberto se a conta escolhida tiver acesso a ele.

| Fluxo | Como apresentar |
| --- | --- |
| Aprovação automática | Abra o **#40** e confira as duas verificações concluídas. |
| Decisão do administrador | Em **Exceções**, abra o **#39** e confira a justificativa antes de aprovar ou recusar. |
| Pedido de exceção | Abra o **#42** com **Ana Martins**. Selecione **Solicitar exceção** e escreva a justificativa. Volte à conta de **Lucas Mendes** para decidir. |
| Teste ausente | Com **Bruno Costa**, abra o **#41**. Escolha **Revisar correção** ou **Ignorar aviso**. Se ignorar, consulte o registro de e-mail no histórico. |
| Nova revisão | Clique em **Nova revisão**, escolha o projeto e a branch e clique em **Iniciar revisão**. A branch `feat/resumo-do-pedido` passa nas verificações e `feat/desconto-progressivo` gera um bloqueio de arquitetura. |

O atalho **Option + Shift + R** no Mac ou **Alt + Shift + R** no Windows restaura apenas a POC offline com os formulários fechados. O banco PostgreSQL da aplicação permanece intacto.

## Executar só a POC original

Com o Node.js instalado, execute na raiz do repositório

```sh
node poc/serve.mjs
```

Abra [http://127.0.0.1:4173/](http://127.0.0.1:4173/). Para usar outra porta, execute `node poc/serve.mjs 4174`. Para encerrar, pressione **Control + C** no terminal.

O servidor usa apenas módulos nativos do Node.js e lê os arquivos de `poc/`. O HTML portátil é uma cópia independente. Alterações no código-fonte não atualizam essa cópia automaticamente.
