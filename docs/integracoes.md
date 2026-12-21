# Integrações do ReviewHub

O ReviewHub recebe eventos do repositório e resultados da pipeline. Ele analisa o diff, registra decisões e publica o status do commit. A plataforma de origem aplica as restrições de merge. O ReviewHub não executa o merge nem aprova em nome de uma pessoa.

## 1. Preparar um projeto de homologação

1. Use uma instalação com autenticação, HTTPS e acesso de rede para os provedores. Deixe `LocalAccess` desativado. **Não associe credenciais ao catálogo de PRs locais.**
2. Como administrador global, cadastre um projeto integrado. Este guia usa o identificador `pedidosapi`. Troque-o nas URLs e nas variáveis pelo identificador cadastrado.
3. Informe o caminho do repositório sem o endereço do servidor e sem `.git`. Para GitLab, use `grupo/subgrupo/repositorio`. Para Bitbucket Cloud, use `workspace/repositorio`.
4. Vincule cada autor a uma única conta ativa com acesso ao projeto, como solicitante ou administrador. Use o **username** do GitLab, sem `@`, ou o **UUID do usuário** no Bitbucket Cloud. O identificador do workspace não identifica o autor.
5. Revise as regras do projeto. Substitua as instruções de desconto do catálogo inicial pelas regras da equipe. Compile e execute os testes na CI. Deixe ao menos uma regra de IA ativa.

O projeto e o número do PR identificam a revisão. O ReviewHub consulta o estado atual na API do provedor. Aceita PRs abertos entre branches do mesmo repositório. Forks e Bitbucket Data Center ficam fora deste adaptador.

## 2. Configurar o servidor

Injete os valores pelo gerenciador de segredos do ambiente. Reinicie o serviço depois de alterar as variáveis. Não publique credenciais no repositório, no Angular ou nos logs da pipeline.

| Variável de ambiente | Valor esperado |
| --- | --- |
| `Integrations__PublicUrl` | URL HTTPS da aplicação, obrigatória no Bitbucket e opcional no GitLab. Exemplo `https://reviewhub.example.org`. |
| `Integrations__Projects__pedidosapi__Token` | Token da conta técnica com permissão para ler PRs e alterações e publicar status. |
| `Integrations__Projects__pedidosapi__WebhookSecret` | Segredo exclusivo do webhook do projeto, conforme a plataforma abaixo. |
| `Integrations__Projects__pedidosapi__CiKey` | Chave aleatória exclusiva da CI, com pelo menos 32 caracteres. Compartilhe apenas com a etapa confiável de envio dos resultados. |
| `Integrations__Projects__pedidosapi__BaseUrl` | Apenas GitLab. Raiz HTTPS da instalação sem `/api/v4`. O padrão é `https://gitlab.com`. |
| `Integrations__Projects__pedidosapi__ApiEmail` | Apenas Bitbucket Cloud. Informe o e-mail da conta Atlassian para usar autenticação Basic com API token. Omita para usar Bearer. |
| `OpenAI__ApiKey` | Chave de projeto da API da OpenAI. Também aceita `OPENAI_API_KEY` quando a primeira variável não foi definida. |
| `OpenAI__Model` | Identificador do modelo habilitado para a Responses API com [saída estruturada](https://developers.openai.com/api/docs/guides/structured-outputs). |

O indicador de configuração verifica os parâmetros disponíveis. A validação de permissões e conectividade acontece com um PR de homologação.

## 3. Cadastrar o webhook

A URL de destino para o projeto deste exemplo é `https://reviewhub.example.org/api/hooks/pedidosapi/repository`. Configure o envio por `POST` em JSON. Preserve o corpo original e os cabeçalhos de assinatura no proxy.

### GitLab

- Configure eventos de merge request. O servidor processa `open`, `reopen`, `update`, `close` e `merge`. Habilite os eventos de encerramento para retirar o PR das pendências.
- Prefira um [token de assinatura](https://docs.gitlab.com/user/project/integrations/webhooks/) com prefixo `whsec_`. O servidor valida `webhook-id`, `webhook-timestamp` e `webhook-signature` com tolerância de cinco minutos. Sincronize o relógio do host.
- Para instalações antigas, configure o mesmo segredo convencional no provedor e em `WebhookSecret`. O servidor confere `X-Gitlab-Token`. Use um segredo sem o prefixo reservado para assinaturas.
- A conta técnica usa [PRIVATE-TOKEN](https://docs.gitlab.com/api/rest/authentication/) na API v4. Valide leitura do [merge request e suas versões de diff](https://docs.gitlab.com/api/merge_requests/) e [publicação de status](https://docs.gitlab.com/api/commits/).

### Bitbucket Cloud

- Selecione os [eventos](https://support.atlassian.com/bitbucket-cloud/docs/event-payloads/) `pullrequest:created`, `pullrequest:updated`, `pullrequest:fulfilled` e `pullrequest:rejected`. O adaptador também reconhece `pullrequest:reopened` quando informado. Configure o [segredo do webhook](https://support.atlassian.com/bitbucket-cloud/docs/manage-webhooks/) para validar `X-Hub-Signature` com HMAC-SHA256.
- Deixe `BaseUrl` sem definição. O adaptador usa a API Cloud em `https://api.bitbucket.org/2.0`. Confira o [tipo de token](https://support.atlassian.com/bitbucket-cloud/docs/using-api-tokens/) da conta técnica.
- Valide a leitura de [pull requests](https://developer.atlassian.com/cloud/bitbucket/rest/api-group-pullrequests/) e da [comparação de commits](https://developer.atlassian.com/cloud/bitbucket/rest/api-group-commits/). O status usa a chave `REVIEWHUB` e a branch de origem em `refname` para [associação ao PR](https://developer.atlassian.com/cloud/bitbucket/rest/api-group-commit-statuses/).

## 4. Informar o resultado da pipeline

Envie uma atualização a cada execução concluída, inclusive quando uma verificação falhar. A etapa de envio deve ficar sob controle da equipe de CI. Mantenha a chave fora de etapas que executam código modificável pelo autor do PR.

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

- `externalId` é o IID do merge request no projeto GitLab ou o ID do pull request no Bitbucket. Não use o ID interno do ReviewHub.
- `sha` deve representar o commit de origem do PR, com 40 ou 64 caracteres hexadecimais. Se a pipeline testar um merge temporário, informe o SHA original de origem.
- `target` é o nome da branch de destino. Envie em todas as execuções. Após reabrir o PR ou mudar o destino no mesmo SHA, o campo é obrigatório e a execução precisa superar a anterior. Uma nova revisão descarta as decisões antigas, inclusive exceções. Enquanto não houver resultado do destino atual, a pipeline deve aguardar.
- `run` é um inteiro positivo e crescente por projeto, PR e SHA. Uma nova tentativa com outro resultado precisa de um número maior.
- `relatedTests` é opcional. Informe até 100 nomes de testes relevantes que já existem no projeto, cada um com até 180 caracteres. Não envie conteúdos de arquivos nem dados sensíveis. O ReviewHub guarda os nomes no banco e os inclui na consulta à IA. Uma nova execução com o mesmo SHA e um conjunto diferente de nomes exige outra análise.
- `results` exige uma entrada por regra de CI ativa. Use `BUILD-01` para compilação, `TEST-01` para testes, `DEP-01` para dependências e `EST-01` para formatação. Compilação e testes são obrigatórios. Envie `passed` como booleano. Em falhas, inclua `detail`. Os campos `file`, `line` positiva e `suggestion` são opcionais.
- Quando a execução for interrompida, não marque verificações ausentes como aprovadas. Repita a execução e envie um relatório completo.

| Resposta | Interpretação |
| --- | --- |
| `202` | Evento ou relatório recebido e enfileirado. A revisão ainda pode estar pendente. |
| `204` | Evento ignorado ou execução de CI repetida ou anterior. |
| `400` ou `422` | Confira o formato, os códigos ativos, a presença de todos os resultados e o SHA. |
| `401` | Confira a chave da CI ou a autenticação e o repositório do webhook. |
| `404` | Confira o identificador do projeto integrado e as configurações exigidas pelo provedor. |

## 5. Conferir a decisão na pipeline

A IA aguarda o primeiro relatório da CI. O webhook sozinho registra o PR como pendente. O status do provedor é assíncrono e pode representar uma execução anterior no mesmo commit.

Depois de enviar o relatório, consulte a decisão pelo mesmo projeto, PR, SHA e número de execução. Use a chave do projeto também nessa chamada.

```http
GET /api/hooks/pedidosapi/ci/42/0123456789abcdef0123456789abcdef01234567?run=107 HTTP/1.1
Host: reviewhub.example.org
X-ReviewHub-Key: <chave-da-ci-do-projeto>
```

Somente libere a etapa com HTTP 200, `allowMerge: true`, `state: "approved"` e os campos `sha` e `run` iguais aos valores enviados. Valide também que a origem do PR ainda aponta para o mesmo commit.

| Retorno | Ação na pipeline |
| --- | --- |
| `pending` | Aguarde e consulte novamente, com um limite de tempo. |
| `warning` ou `blocked` | Mantenha o merge bloqueado até a decisão. Consulte de novo após a ação humana. |
| HTTP 409 | Outra execução substituiu o relatório. Descarte o resultado antigo. |
| Erro de rede, tempo esgotado, resposta ausente ou inválida | Não libere. Confira as entregas em **Projetos e integrações**. |

## 6. Validar os resultados e proteger a branch

| Situação no ReviewHub | GitLab | Bitbucket Cloud |
| --- | --- | --- |
| Aguardando uma verificação | `pending` | `INPROGRESS` |
| Aviso aguardando decisão ou bloqueio | `failed` | `FAILED` |
| Aprovação | `success` | `SUCCESSFUL` |

1. Abra um PR pequeno de homologação. Confira a conta do autor, o SHA e a branch. Antes do relatório da CI, confira que o commit está pendente no provedor.
2. Envie o relatório de falha acima com os dados do PR. Confira o bloqueio e repita o mesmo `run` para verificar que o relatório duplicado retorna `204`.
3. Corrija a falha, atualize o SHA e envie os resultados reais da nova execução. Confira a atualização do status no provedor. Uma decisão vale apenas para o achado e o commit correspondentes.
4. Teste um aviso ignorado e uma exceção aprovada. Confira o histórico e as tarefas de entrega. Se outro controle do provedor continuar falhando, a exceção concedida no ReviewHub não altera esse controle.
5. Restrinja push direto na branch protegida e valide na plataforma que um resultado ausente, pendente ou reprovado realmente impede o merge. Teste também duas pipelines simultâneas e um novo commit antes da conclusão da IA.

No GitLab, confira as [permissões da branch](https://docs.gitlab.com/user/project/repository/branches/protection_rules/) e a opção [Pipelines must succeed](https://docs.gitlab.com/user/project/merge_requests/auto_merge/). Confirme que o job externo `ReviewHub` pertence à pipeline que decide o merge, especialmente quando há pipelines tanto de branch como de merge request.

No Bitbucket Cloud, configure os [merge checks de builds](https://support.atlassian.com/bitbucket-cloud/docs/suggest-or-require-checks-before-a-merge/). Para impedir o merge com verificações pendentes, confira o plano Premium e a opção `Prevent a merge with unresolved merge checks`. Verifique se outros builds bem-sucedidos podem satisfazer a contagem sem o ReviewHub.

**Se a plataforma permitir merge quando falta o status do ReviewHub, mantenha a aprovação humana e configure uma verificação obrigatória na pipeline antes de liberar o piloto.**

## Diagnóstico e decisões manuais

Em **Projetos e integrações**, use **Testar conexões** em um projeto integrado. Um administrador pode verificar a leitura do repositório, o acesso ao modelo da OpenAI e a conexão SMTP. O teste não gera uma revisão nem envia e-mail. O diagnóstico da CI confirma a presença da chave. Use a execução de homologação para conferir a comunicação real.

Se o revisor não concluir a análise, inclusive em um PR só com remoções, a fila faz as três novas tentativas. Após a última falha de análise, o PR fica disponível em **Exceções** para revisão humana. Um administrador do projeto diferente do autor deve conferir as alterações no provedor e justificar a conclusão. Essa ação substitui somente a análise da IA. A CI continua obrigatória. Falhas de acesso ao repositório, de identificação do autor ou de recebimento da pipeline precisam de correção na origem.

## Limites e tratamento de falhas

- O adaptador analisa diffs de texto em UTF-8 com até 64 KiB e 100 arquivos. Diffs incompletos, binários, sem linhas adicionadas ou fora do formato suportado interrompem a revisão. Se a consulta ao repositório falhar antes da importação, o PR pode ainda não aparecer na lista.
- A OpenAI recebe o título, as regras ativas de IA, a relação de testes e o diff anotado. O servidor salva no máximo 240 caracteres da linha adicionada associada a cada achado para exibi-la no detalhe do PR. O diff completo não é armazenado. O parâmetro `store=false` não substitui os [controles de retenção do provedor](https://developers.openai.com/api/docs/guides/your-data). Valide esses controles com a empresa antes de usar código real.
- A verificação considera o diff e os nomes de testes enviados pela CI. O código fora do PR não é indexado. A IA só pode bloquear pela regra `ARQ-01`, com referência válida a uma linha adicionada. Falta de teste gera aviso.
- Uma recusa, uma resposta incompleta ou uma referência inexistente não libera o commit. A fila tenta novamente após 15 segundos, 1 minuto e 5 minutos. Depois de corrigir a configuração, um administrador do projeto pode repetir a tarefa que falhou.
