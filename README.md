# ReviewHub

O ReviewHub apresenta o fluxo de revisão de pull requests por CI e IA. Nesta versão visual, os projetos são fictícios e as decisões ficam no navegador. Não há integração com repositórios, autenticação ou envio de e-mails.

## Apresentar no Mac

1. Baixe o ZIP pelo botão **Code → Download ZIP** no GitHub e descompacte a pasta. Se você já clonou o repositório, use a pasta do clone.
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

Para repetir a apresentação do início, use **Option + Shift + R** no Mac ou **Alt + Shift + R** no Windows, com os formulários fechados. Confirme a restauração apenas se quiser apagar as decisões e os PRs criados nessa cópia local.

## Executar o código-fonte

Com o Node.js instalado, execute na raiz do repositório

```sh
node poc/serve.mjs
```

Abra [http://127.0.0.1:4173/](http://127.0.0.1:4173/). Para usar outra porta, execute `node poc/serve.mjs 4174`. Para encerrar, pressione **Control + C** no terminal.

O servidor usa apenas módulos nativos do Node.js e lê os arquivos de `poc/`. O HTML portátil é uma cópia independente. Alterações no código-fonte não atualizam essa cópia automaticamente.
