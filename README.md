# ReviewHub

Esta demonstração simula a revisão de pull requests por CI e IA. Os projetos e as decisões são fictícios. Nenhum PR real é alterado e nenhum e-mail é enviado.

## Apresentar no Mac

1. Baixe o ZIP pelo botão **Code → Download ZIP** no GitHub e descompacte a pasta. Se você já clonou o repositório, use a pasta do clone.
2. Abra [Code Review Automatizado.pdf](Code%20Review%20Automatizado.pdf) no app **Pré-Visualização**. Para apresentar as 12 páginas, escolha **Visualizar > Apresentação de Slides**.
3. Abra **ReviewHub.html** no Safari ou no Chrome. Esse arquivo inclui a aplicação, as fontes e as imagens. Ele funciona offline, sem instalar Node.js.

Na POC, use **Guia da demo** para conhecer os exemplos ou **Simular PR** para escolher um cenário. Para repetir a apresentação, clique em **Reiniciar demo**.

## Executar o código-fonte

Com o Node.js instalado, execute na raiz do repositório

```sh
node poc/serve.mjs
```

Abra [http://127.0.0.1:4173/](http://127.0.0.1:4173/). Para usar outra porta, execute `node poc/serve.mjs 4174`. Para encerrar, pressione **Control + C** no terminal.

O servidor usa apenas módulos nativos do Node.js e lê os arquivos de `poc/`. O HTML portátil é uma cópia independente. Alterações no código-fonte não atualizam essa cópia automaticamente.
