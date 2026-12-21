# Manutenção do ReviewHub

## Como acompanhar uma requisição

A solução contém a API e [ReviewHub.Tests](../Tests/ReviewHub.Tests/). Cada entidade e enum tem seu próprio arquivo em Dominio. O código da aplicação usa português. Os nomes das rotas, dos campos JSON, das configurações de integração e das colunas PostgreSQL preservam os contratos existentes.

Cada tipo em [DTOs](../api/DTOs/) tem um arquivo próprio com o sufixo `DTO`. Por exemplo, [DecisaoRevisaoDTO.cs](../api/DTOs/DecisaoRevisaoDTO.cs) define os dados que o Angular envia quando alguém decide uma revisão.

[Dominio](../api/Dominio/) contém apenas entidades e enums. As regras de negócio ficam em [Servicos](../api/Servicos/). Por exemplo, [Revisao](../api/Dominio/Revisao.cs) guarda as verificações do PR. [SituacaoRevisao](../api/Servicos/SituacaoRevisao.cs) calcula o estado a partir delas sempre que o painel, a pipeline ou uma integração precisam consultá-lo.

Os controllers recebem [interfaces de serviços](../api/Servicos/Interfaces/) e os serviços acessam o banco pelas [interfaces de repositórios](../api/Repositorios/Interfaces/). O [Program.cs](../api/Program.cs) associa cada interface à implementação usada durante a requisição. Ao adicionar um método público, atualize a interface e a implementação correspondente.

Para acompanhar um pedido de exceção, siga o caminho de `POST /api/reviews/{id}/actions`.

1. [RevisoesController.DecidirAsync](../api/Controllers/RevisoesController.cs) recebe o pedido e devolve a resposta HTTP. O [filtro de sessão](../api/Filtros/FiltroSessao.cs) já verificou a conta.
2. [ServicoRevisoes.DecidirAsync](../api/Servicos/ServicoRevisoes.cs) consulta o PR, verifica a permissão, compara a versão e valida o commit. [FluxoRevisao](../api/Servicos/FluxoRevisao.cs) define as ações permitidas e aplica a decisão.
3. [RepositorioRevisoes](../api/Repositorios/RepositorioRevisoes.cs) executa o SQL pelo Dapper. O `UPDATE` exige a versão anterior. Se outro usuário já mudou o PR, a API devolve HTTP 409. Quando a decisão também gera uma entrega, [RepositorioEntregas](../api/Repositorios/RepositorioEntregas.cs) grava ambas na mesma transação.

## Padrão dos serviços

Escreva o fluxo em português do Brasil, com tipos explícitos, quatro espaços por nível e chaves em todas as condições e laços. Separe as etapas com uma linha em branco. Prefira nomes que expliquem a decisão, como `PodeListarConta` e `ValidarJustificativa`.

Use blocos de código nos métodos. Uma expressão simples para buscar por identificador ou ordenar por nome é suficiente. Quando houver validações, permissões ou várias transformações, use `foreach` e condições explícitas. Evite juntar filtros, decisões e criação de DTOs na mesma expressão.

Em [ServicoRevisoes.DecidirAsync](../api/Servicos/ServicoRevisoes.cs), acompanhe a leitura do PR, as validações de acesso e versão, a aplicação da decisão e a gravação. [FluxoRevisao](../api/Servicos/FluxoRevisao.cs) concentra as ações permitidas e o registro da justificativa.

## Padrão dos repositórios

Cada método deve permitir ler a consulta inteira, identificar os parâmetros e conferir o retorno no mesmo lugar.

1. Escreva os nomes de métodos, variáveis, parâmetros e propriedades em português do Brasil. Use tipos explícitos em C# e alinhe as colunas do SQL. Preserve os nomes existentes no banco e use aliases como `"Name" AS "Nome"`.
2. Declare o SQL completo dentro do método que o executa. Repita as colunas mesmo quando duas consultas forem parecidas. Não compartilhe trechos de SQL, filtros ou listas de colunas entre métodos. Cada consulta deve poder mudar de forma independente.
3. Monte o `CommandDefinition` com os parâmetros, o cancelamento e a transação, quando houver. Passe os valores como parâmetros do Dapper. Use `QuerySingleOrDefaultAsync` para uma linha opcional, `QueryAsync` para listas e `ExecuteAsync` para gravar sem retorno de dados.
4. Prefira a entidade de [Dominio](../api/Dominio/) quando o resultado corresponder ao modelo. Para contagens e verificações de existência, use o tipo simples correspondente.
5. Quando o formato do banco exigir conversão, crie um DTO em [api/DTOs](../api/DTOs/), em arquivo próprio com o sufixo `DTO`. O DTO contém apenas dados. Faça a conversão no repositório e mantenha as regras de negócio nos serviços. Não declare tipos de retorno dentro do repositório.

Em [RepositorioProjetos.ObterAsync](../api/Repositorios/RepositorioProjetos.cs), o Dapper preenche `Projeto` diretamente. Em [RepositorioRevisoes.ObterAsync](../api/Repositorios/RepositorioRevisoes.cs), o banco devolve o conteúdo da revisão em JSON. O método lê [RevisaoBancoDTO](../api/DTOs/RevisaoBancoDTO.cs) e devolve `RegistroRevisao` ao serviço.

## Onde alterar cada comportamento

| Necessidade | Ponto de entrada |
| --- | --- |
| Entender o estado de aprovação | [SituacaoRevisao.cs](../api/Servicos/SituacaoRevisao.cs) calcula o resultado do PR, da CI e da IA. [ServicoPipeline.cs](../api/Servicos/ServicoPipeline.cs) confere o commit e a execução antes de liberar o merge. |
| Editar regras do projeto | Use **Regras de revisão**. Para uma nova regra, veja [CodigosRegra.cs](../api/Servicos/CodigosRegra.cs), [CatalogoRegras.cs](../api/Servicos/CatalogoRegras.cs) e [ServicoProjetos.cs](../api/Servicos/ServicoProjetos.cs). |
| Ajustar as integrações | [IntegracoesController.cs](../api/Controllers/IntegracoesController.cs) recebe os eventos. [ServicoSincronizacao.cs](../api/Servicos/ServicoSincronizacao.cs) concilia versão, CI e IA. Os clientes ficam em [Integracoes](../api/Integracoes/). |
| Alterar e-mail ou repetição de falhas | [ServicoEmail.cs](../api/Integracoes/ServicoEmail.cs) e [ServicoEntregas.cs](../api/Servicos/ServicoEntregas.cs). |
| Revisar autenticação e permissões | [ServicoSessao.cs](../api/Servicos/ServicoSessao.cs), [ServicoPermissoes.cs](../api/Servicos/ServicoPermissoes.cs) e [ServicoContas.cs](../api/Servicos/ServicoContas.cs). |
| Entender o que chega ao navegador | [ServicoPainel.cs](../api/Servicos/ServicoPainel.cs) limita os dados ao usuário. [models.ts](../web/src/app/core/models.ts) descreve a resposta e [workspace.ts](../web/src/app/core/workspace.ts) centraliza as chamadas. |
| Alterar uma página | Procure a rota em [routes.ts](../web/src/app/routes.ts) e abra o componente correspondente. Componentes compartilhados ficam em [shared](../web/src/app/shared/). |
| Mudar o visual | [styles.css](../web/src/styles.css) importa os estilos globais por assunto. Cores e tipografia estão em [base.css](../web/src/styles/base.css). Cada página pode ter seu próprio CSS. |
| Alterar um cenário local | [Servicos/Local](../api/Servicos/Local/) reúne as branches de exemplo, as verificações simuladas e o histórico inicial. |
| Alterar os dados iniciais | [local.sql](../api/Dados/CargaInicial/local.sql) contém as contas, os projetos e os comandos de inserção. [CargaLocal.cs](../api/Dados/CargaInicial/CargaLocal.cs) envia ao SQL as regras e os PRs de [HistoricoLocal.cs](../api/Servicos/Local/HistoricoLocal.cs). |

## Como uma revisão evolui

1. A API valida o webhook ou a chave da CI. O serviço em segundo plano carrega o estado atual do PR e identifica o autor pela conta vinculada.
2. A CI fornece os resultados objetivos. A primeira execução válida de cada commit fornece também a lista opcional de testes. A IA recebe o diff e as instruções ativas. As regras do servidor definem a gravidade.
3. Cada achado pode exigir uma ação diferente. A precedência é bloqueio, análise pendente, aviso e aprovação. A falta de uma das duas origens impede a aprovação.
4. O navegador envia somente a ação, o motivo, a versão e os identificadores. A API busca o autor da sessão e valida a permissão no projeto. Uma decisão concorrente ou um novo commit exige recarregar os dados.
5. A gravação da decisão inclui o histórico e o registro local das notificações. Publicação no repositório e envio de e-mail exibem **Aguarda implementação**. O processamento de entregas externas está desligado.

A decisão vale para o mesmo commit, destino e achado. O encerramento do PR bloqueia ações e preserva o histórico. Uma reabertura inicia nova avaliação. Um commit novo preserva o histórico e exige revisão. Se a lista de testes relacionados mudar no mesmo SHA, a IA reavalia a alteração. Uma alteração na configuração de regras vale para as próximas análises.

## Persistência e operação

- O Dapper executa os comandos SQL e o Npgsql fornece a conexão com o PostgreSQL. A tabela de PRs guarda cada revisão e seu histórico em uma coluna `jsonb`, com índices de acesso e uma versão para concorrência. A leitura ignora os campos calculados `State`, `CiState`, `AiState` e `HasRequest` dos registros antigos. Novas gravações guardam as verificações e omitem esses quatro campos. A sequência `review_ids` reserva um número por PR, inclusive em criações simultâneas.
- [InicializacaoBanco.cs](../api/Dados/InicializacaoBanco.cs) aplica os scripts pendentes em ordem de nome, registra cada arquivo na tabela `reviewhub_migracoes` e verifica se a base precisa da primeira carga. A transação protege essas etapas. O perfil local exige `Development` e `LocalAccess=true`. Em produção, use uma base separada e as variáveis do primeiro administrador indicadas no [README](../README.md).
- Para mudar o esquema, adicione um novo arquivo numerado em [Dados/Migracoes](../api/Dados/Migracoes/), por exemplo `002_indice_revisoes.sql`. Preserve os arquivos já aplicados. O projeto inclui os scripts automaticamente ao compilar. Revise o SQL, prepare um backup e valide em um banco vazio e em uma cópia do banco anterior. Preserve a compatibilidade do JSON dos PRs antigos, inclusive os códigos numéricos dos enums.
- Use uma instância por banco. A fila tenta novamente entregas que falharam. O envio externo pode se repetir se o processo parar depois de enviar e antes de registrar o sucesso. Para operar com várias réplicas, primeiro implemente reserva distribuída das tarefas.
- O painel carrega os PRs autorizados e seu histórico em uma resposta. A busca e a paginação são feitas no cliente. Antes de um uso com alto volume, meça o tamanho da resposta e migre a paginação e os indicadores para consultas no servidor.

## Verificação antes de entregar

Comece por `dotnet test ReviewHub.sln -c Release`. Os testes acompanham a estrutura da API em `Tests/ReviewHub.Tests`. Compile o Angular e a API em modo Release. Use o perfil local e configure `ConnectionStrings__ReviewHub` com um banco PostgreSQL vazio e exclusivo para testes.

| Caso | Ação | Resultado esperado |
| --- | --- | --- |
| Aprovação | Abrir o PR 40 | CI e IA concluídas, sem pendências. |
| Exceção | Ana solicita no PR 42. Lucas aprova. | A ação exige justificativa, registra os dois atores e libera o commit. |
| Novo commit | Ana envia novo commit no PR 42 | A exceção anterior deixa de liberar a nova versão. |
| Aviso | Bruno ignora o aviso do PR 41 | O histórico registra o aviso e a notificação. O projeto local não envia e-mail externo. |
| Múltiplas pendências | Ana resolve o aviso do PR 34 | A dependência proibida mantém o bloqueio. |
| Falha de análise | Repetir a revisão do PR 36 | O estado pendente só muda após a nova análise. |
| Escopo | Entrar como Rafael e depois como Marina | Rafael vê apenas a API do Consultivo. Marina pode consultar todos os projetos, sem aprovar exceções. |
| Revisão humana | Criar um PR local com a branch `refactor/remover-legado` | Outro administrador pode concluir a análise com justificativa. A aprovação continua dependendo da CI. |
| Concorrência | Abrir uma mesma exceção em duas abas e decidir em uma delas | A versão antiga não permite uma segunda decisão. |
| Persistência | Decidir uma exceção e reiniciar a API usando o mesmo banco | A decisão permanece e a carga inicial não duplica os registros. |
| Integração | Abrir a aba **Integração** do projeto | A tela exibe **Aguarda implementação**. As [rotas externas](integracoes.md) retornam HTTP 501 e não acionam provedores. |
