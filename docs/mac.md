# Rodar o ReviewHub no Mac

Instale o [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) e o [Homebrew](https://brew.sh/). Em um novo Terminal, instale as outras dependências uma única vez.

```sh
brew install node@24 postgresql@17
```

Na raiz do repositório, execute o mesmo comando sempre que quiser abrir o sistema.

```sh
bash run-local.sh
```

Aguarde a compilação e abra [localhost:5080](http://localhost:5080/). O script baixa dependências, compila o Angular e inicia o PostgreSQL e a API. Na primeira execução, a API cria as tabelas e carrega cinco contas, quatro projetos e 16 PRs.

Use **Control + C** no Terminal para encerrar a aplicação e o PostgreSQL do ReviewHub. Suas decisões ficam no banco `reviewhub_local`, em `~/Library/Application Support/ReviewHub/postgres17`. Rodar o comando outra vez preserva essas alterações.

O banco usa um socket privado do seu usuário no Mac, sem expor uma porta de rede. O script funciona mesmo se já houver outro PostgreSQL na máquina e dispensa `brew services start`. O log fica em `~/Library/Application Support/ReviewHub/postgres.log`.
