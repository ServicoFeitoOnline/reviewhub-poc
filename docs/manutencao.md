# Manutenção do ReviewHub

## Onde alterar cada comportamento

| Necessidade | Ponto de entrada |
| --- | --- |
| Entender o estado de aprovação | [Review.cs](../api/Domain/Review.cs) calcula o resultado do PR e de cada origem. |
| Mudar uma ação ou sua permissão | [ReviewWorkflow.cs](../api/Domain/ReviewWorkflow.cs) oferece as ações e valida as decisões. [ReviewCommands.cs](../api/Reviews/ReviewCommands.cs) confere escopo, versão e SHA. |
| Editar regras do projeto | Use **Regras de revisão**. Para um novo tipo de verificação, veja [RuleIds.cs](../api/Domain/RuleIds.cs), [Project.cs](../api/Data/Project.cs) e o contrato da origem. |
| Ajustar as integrações | [Hooks.cs](../api/Reviews/Hooks.cs) recebe os eventos. [RepositorySync.cs](../api/Delivery/RepositorySync.cs) concilia versão, CI e IA. Os adaptadores ficam em [Integrations](../api/Integrations/). |
| Alterar e-mail ou repetição de falhas | [Mailer.cs](../api/Delivery/Mailer.cs) e [DeliveryWorker.cs](../api/Delivery/DeliveryWorker.cs). |
| Revisar autenticação e permissões | [Session.cs](../api/Access/Session.cs), [Account.cs](../api/Data/Account.cs) e [Administration.cs](../api/Access/Administration.cs). |
| Entender o que chega ao navegador | [WorkspaceQuery.cs](../api/Reviews/WorkspaceQuery.cs) limita os dados ao usuário. [models.ts](../web/src/app/core/models.ts) descreve a resposta e [workspace.ts](../web/src/app/core/workspace.ts) centraliza as chamadas. |
| Alterar uma página | Procure a rota em [routes.ts](../web/src/app/routes.ts) e abra o componente correspondente. Componentes compartilhados ficam em [shared](../web/src/app/shared/). |
| Mudar o visual | [styles.css](../web/src/styles.css) importa os estilos globais por assunto. Cores e tipografia estão em [base.css](../web/src/styles/base.css). Cada página pode ter seu próprio CSS. |
| Alterar os dados iniciais | [local.sql](../api/Data/Seed/local.sql) contém as contas, os projetos e os comandos de inserção. [LocalSeed.cs](../api/Data/Seed/LocalSeed.cs) envia ao SQL as regras de [Project.cs](../api/Data/Project.cs) e os PRs com histórico de [LocalHistory.cs](../api/Domain/Local/LocalHistory.cs). |

## Como uma revisão evolui

1. A API valida o webhook ou a chave da CI. O serviço em segundo plano carrega o estado atual do PR e identifica o autor pela conta vinculada.
2. A CI fornece os resultados objetivos. A primeira execução válida de cada commit fornece também a lista opcional de testes. A IA recebe o diff e as instruções ativas. As regras do servidor definem a gravidade.
3. Cada achado pode exigir uma ação diferente. A precedência é bloqueio, análise pendente, aviso e aprovação. A falta de uma das duas origens impede a aprovação.
4. O navegador envia somente a ação, o motivo, a versão e os identificadores. A API busca o autor da sessão e valida a permissão no projeto. Uma decisão concorrente ou um novo commit exige recarregar os dados.
5. A gravação da decisão inclui o histórico e as tarefas de entrega. O serviço publica o estado do commit e envia e-mail quando aplicável. Confira **Projetos e integrações → Entregas recentes** para diagnosticar falhas.

Decisões permanecem válidas apenas no mesmo SHA e para achados iguais. Um commit novo preserva o histórico e exige revisão. Se a lista de testes relacionados mudar no mesmo SHA, a IA reavalia a alteração. Uma alteração na configuração de regras vale para as próximas análises.

## Persistência e operação

- O servidor usa EF Core com Npgsql. Contas, projetos, regras, relatórios e entregas têm tabelas próprias. A tabela de PRs guarda cada revisão e seu histórico em uma coluna `jsonb`, com índices de acesso e uma versão para concorrência. A sequência `review_ids` reserva um número por PR, inclusive em criações simultâneas.
- [Initialize.cs](../api/Data/Initialize.cs) aplica as migrações e abre uma transação para a primeira carga. O SQL faz parte do assembly da API e recebe parâmetros gerados no início. O perfil local exige `Development` e `LocalAccess=true`. Em produção, use uma base separada e as variáveis do primeiro administrador indicadas no [README](../README.md).
- Ao mudar o schema, gere uma migração com o CLI do EF Core 10. Revise o SQL, prepare um backup e valide com um banco vazio e uma cópia do banco anterior. A inicialização aplica as migrações pendentes. Preserve a compatibilidade de leitura do JSON dos PRs antigos, inclusive os valores numéricos dos enums.
- Use uma instância por banco. A fila tenta novamente entregas que falharam. O envio externo pode se repetir se o processo parar depois de enviar e antes de registrar o sucesso. Para operar com várias réplicas, primeiro implemente reserva distribuída das tarefas.
- O painel carrega os PRs autorizados e seu histórico em uma resposta. A busca e a paginação são feitas no cliente. Antes de um uso com alto volume, meça o tamanho da resposta e migre a paginação e os indicadores para consultas no servidor.

## Verificação antes de entregar

Compile o Angular e a API em modo Release. Use o perfil local e configure `ConnectionStrings__ReviewHub` com um banco PostgreSQL vazio e exclusivo para testes.

| Caso | Ação | Resultado esperado |
| --- | --- | --- |
| Aprovação | Abrir o PR 40 | CI e IA concluídas, sem pendências. |
| Exceção | Ana solicita no PR 42. Lucas aprova. | A ação exige justificativa, registra os dois atores e libera o commit. |
| Novo commit | Ana envia novo commit no PR 42 | A exceção anterior deixa de liberar a nova versão. |
| Aviso | Bruno ignora o aviso do PR 41 | O histórico registra o aviso e a notificação. O projeto local não envia e-mail externo. |
| Múltiplas pendências | Ana resolve o aviso do PR 34 | A dependência proibida mantém o bloqueio. |
| Falha de análise | Repetir a revisão do PR 36 | O estado pendente só muda após a nova análise. |
| Escopo | Entrar como Rafael e depois como Marina | Rafael vê apenas a API do Consultivo. Marina pode consultar todos os projetos, sem aprovar exceções. |
| Concorrência | Abrir uma mesma exceção em duas abas e decidir em uma delas | A versão antiga não permite uma segunda decisão. |
| Persistência | Decidir uma exceção e reiniciar a API usando o mesmo banco | A decisão permanece e a carga inicial não duplica os registros. |
| Integração | Seguir o [roteiro de homologação](integracoes.md) | Somente a execução aprovada do SHA atual libera a etapa obrigatória. |
