# Integrações do ReviewHub

## O que funciona em localhost

O administrador global pode abrir **Projetos e integrações → Novo projeto** e cadastrar uma URL HTTPS ou um caminho sem credenciais. Para completar um cadastro existente, use **Configurar projeto → Dados e repositório**.

| Plataforma | Exemplo de URL | Caminho salvo | Identidade opcional do autor |
| --- | --- | --- | --- |
| GitLab | `https://gitlab.com/grupo/subgrupo/pedidos.git` | `grupo/subgrupo/pedidos` | Nome de usuário sem `@` |
| Bitbucket Cloud | `https://bitbucket.org/equipe/pedidos` | `equipe/pedidos` | UUID do usuário |

O sistema valida o formato e salva o vínculo no PostgreSQL. É possível deixar o endereço em branco e preenchê-lo depois. Após o vínculo, trocar de repositório exige um novo projeto para preservar o histórico.

A aba **Equipe e acessos** permite vincular usuários, cadastrar identidades e definir perfis. Os [convites e links de recuperação](../README.md#convidar-pessoas-e-definir-acessos) funcionam localmente. As opções de monitoramento e de atuação do robô no GitLab ficam salvas como preferências.

## Aguarda implementação

A aba **Integração** identifica as ações pendentes. Nenhuma preferência ativa uma conexão externa.

| Área | Atividades pendentes |
| --- | --- |
| Acesso técnico | Gravar credenciais externas, usar chaves e testar conexões. |
| E-mail | Enviar convites, recuperar senha por e-mail e avisar o responsável técnico. |
| GitLab e Bitbucket | Consultar repositórios, instalar ou receber webhooks, importar PRs e publicar o status do commit. |
| Pipeline | Receber resultados de CI e informar uma decisão de merge. |
| OpenAI | Enviar código e regras para análise e processar achados reais. |
| Robô do GitLab | Comentar, aprovar ou retirar o próprio voto em um merge request. |

Para testar as decisões, use os PRs da carga inicial no [roteiro de apresentação](../README.md#roteiro-de-apresentação). Os resultados locais não interferem em branches, pipelines nem aprovações externas.

## Referência técnica futura

Os formatos a seguir preservam a proposta de integração para uma etapa posterior. **As rotas, respostas e opções descritas abaixo não constituem uma integração ativa.** O projeto fictício usa o identificador `pedidosapi`.

### Eventos do repositório

A rota proposta para o webhook é `POST /api/hooks/pedidosapi/repository`, com corpo JSON. O identificador do projeto e o número externo do PR identificariam a revisão. O escopo inicial previsto cobre branches do mesmo repositório.

| Plataforma | Eventos previstos | Cabeçalhos previstos |
| --- | --- | --- |
| GitLab | `open`, `reopen`, `update`, `close`, `merge` | `webhook-id`, `webhook-timestamp` e `webhook-signature` ou `X-Gitlab-Token` |
| Bitbucket Cloud | `pullrequest:created`, `pullrequest:updated`, `pullrequest:fulfilled`, `pullrequest:rejected`, `pullrequest:reopened` | `X-Hub-Signature` |

Os eventos previstos devem preservar o corpo original para a verificação de assinatura. A proposta associa cada autor a uma conta ativa com convite concluído e perfil de solicitante ou administrador no projeto.

### Formato proposto para resultados da CI

```http
POST /api/hooks/pedidosapi/ci HTTP/1.1
Host: reviewhub.example.org
Content-Type: application/json
X-ReviewHub-Key: <chave-da-ci-do-projeto>

{
  "externalId": 42,
  "target": "main",
  "sha": "0123456789abcdef0123456789abcdef01234567",
  "run": 107,
  "relatedTests": ["PedidoTests.CompraDe500_NaoAplicaDesconto"],
  "results": [
    { "code": "BUILD-01", "passed": true },
    {
      "code": "TEST-01",
      "passed": false,
      "detail": "O total esperado era R$ 500 e o teste recebeu R$ 450.",
      "file": "PedidoTests.cs",
      "line": 42,
      "suggestion": "Confira se a promoção só vale acima de R$ 500."
    },
    { "code": "DEP-01", "passed": true },
    { "code": "EST-01", "passed": true }
  ]
}
```

| Campo | Significado previsto |
| --- | --- |
| `externalId` | IID do merge request no projeto GitLab ou ID do PR no Bitbucket. |
| `sha` | Commit de origem do PR com 40 ou 64 caracteres hexadecimais, inclusive se a pipeline testar um merge temporário. |
| `target` | Branch de destino. Reabrir ou trocar o destino exige nova execução e decisão. |
| `run` | Inteiro positivo e crescente por projeto, PR e SHA. Uma nova tentativa com outro resultado exige número maior. |
| `relatedTests` | Lista opcional de até 100 nomes de testes, com até 180 caracteres cada. Uma mudança na lista exige outra análise. |
| `results` | Uma entrada por regra de CI ativa. Compilação (`BUILD-01`) e testes (`TEST-01`) são obrigatórios. Dependências (`DEP-01`) e formatação (`EST-01`) dependem das regras ativas. |

Cada resultado teria `passed` booleano e, em caso de falha, `detail`. Os campos `file`, `line` positiva e `suggestion` seriam opcionais. Uma execução interrompida não deveria aprovar verificações ausentes.

| Resposta proposta | Significado |
| --- | --- |
| `202` | Recebido para processamento. |
| `204` | Evento ignorado ou execução repetida ou anterior. |
| `400` ou `422` | Formato inválido ou resultados incompletos. |
| `401` | Falha de autenticação da CI ou do webhook. |
| `404` | Projeto ou relatório não encontrado. |

### Consulta futura da decisão

```http
GET /api/hooks/pedidosapi/ci/42/0123456789abcdef0123456789abcdef01234567?run=107 HTTP/1.1
Host: reviewhub.example.org
X-ReviewHub-Key: <chave-da-ci-do-projeto>
```

A proposta exige HTTP `200`, `allowMerge: true`, `state: "approved"` e correspondência de projeto, PR, SHA e execução. Um novo commit ou relatório substitui a decisão anterior. HTTP `409` indicaria execução superada. Uma resposta ausente, inválida ou atrasada manteria o merge bloqueado.

| Decisão prevista | GitLab | Bitbucket Cloud |
| --- | --- | --- |
| Aguardando verificação (`pending`) | `pending` | `INPROGRESS` |
| Aviso (`warning`) ou bloqueio (`blocked`) | `failed` | `FAILED` |
| Aprovação (`approved`) | `success` | `SUCCESSFUL` |

Antes de adotar o bloqueio de merge, a equipe precisará validar a proteção da branch, a etapa obrigatória de CI e o comportamento diante de execuções simultâneas, ausência de status e novos commits. Uma exceção local não deve substituir verificações do provedor.

### Análise de código prevista

A proposta considera o título, as regras ativas de IA, os testes relacionados e o diff anotado em UTF-8. Os limites propostos são 64 KiB, 100 arquivos e até 240 caracteres da linha associada ao achado. A regra `ARQ-01` poderia bloquear com referência válida a uma linha adicionada. A ausência de teste geraria um aviso. Em caso de resposta incompleta ou diff incompatível, a proposta prevê novas tentativas após 15 segundos, 1 minuto e 5 minutos, seguidas de revisão humana.

### Nomes de configuração reservados

A tabela registra os nomes usados no desenho anterior. **Não configure chaves para utilizar esta versão.** Esses nomes não habilitam os recursos pendentes.

| Área | Nomes propostos |
| --- | --- |
| Endereço público | `Integrations__PublicUrl` |
| Projeto | `Integrations__Projects__pedidosapi__Token`, `Integrations__Projects__pedidosapi__WebhookSecret`, `Integrations__Projects__pedidosapi__CiKey` |
| Instância GitLab | `Integrations__Projects__pedidosapi__BaseUrl` |
| Conta Bitbucket Cloud | `Integrations__Projects__pedidosapi__ApiEmail` |
| Análise de código | `OpenAI__ApiKey`, `OPENAI_API_KEY`, `OpenAI__Model` |
| Serviço de e-mail | `Smtp__Host`, `Smtp__Port`, `Smtp__From`, `Smtp__Username`, `Smtp__Password` |
