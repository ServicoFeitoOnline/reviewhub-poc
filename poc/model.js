// Dados fictícios para a demonstração. Nenhuma operação acessa serviços externos.
(() => {
  "use strict";

  const projects = [
    { id: "api", name: "API do Consultivo", platform: "GitLab", pipeline: "GitLab CI", tech: "C# / .NET" },
    { id: "portal", name: "Portal do Cliente", platform: "Bitbucket", pipeline: "Bitbucket Pipelines", tech: "Angular" },
    { id: "pedidos", name: "Serviço de Pedidos", platform: "GitLab", pipeline: "Jenkins", tech: "Java" },
    { id: "mobile", name: "App de Vendas", platform: "Bitbucket", pipeline: "Bitbucket Pipelines", tech: "JavaScript" }
  ];

  const allProjects = projects.map(p => p.id);
  const people = [
    { id: "lucas", name: "Lucas Mendes", role: "admin", projects: allProjects },
    { id: "ana", name: "Ana Martins", role: "author", projects: allProjects },
    { id: "bruno", name: "Bruno Costa", role: "author", projects: allProjects },
    { id: "gestor", name: "Marina Alves", role: "manager", projects: allProjects },
    { id: "rafa", name: "Rafael Souza", role: "admin", projects: ["api"] }
  ];

  const scenarios = [
    ["clean", "Aprovação automática", "As verificações passam e o PR segue sem intervenção.", "Atualizar resumo do pedido"],
    ["test", "Teste obrigatório falhou", "A CI identifica um desconto indevido em uma compra de R$ 500.", "Revisar limite da promoção"],
    ["missing", "Teste unitário ausente", "Os testes passam, mas a IA identifica um cenário sem cobertura.", "Validar desconto no carrinho"],
    ["architecture", "Regra de arquitetura", "A IA aponta um cálculo fora da camada prevista pelo projeto.", "Ajustar cálculo de desconto progressivo"],
    ["format", "Formatação", "A CI sinaliza uma linha fora do padrão de indentação.", "Ajustar exibição do total do pedido"],
    ["business", "Regra de negócio", "A IA pede confirmação sobre a mudança de 10% para 15%.", "Atualizar percentual da campanha"],
    ["offline", "Análise interrompida", "O serviço de análise está indisponível e a revisão precisa ser repetida.", "Atualizar dados do cliente"],
    ["mixed", "Bloqueio e aviso", "A CI encontra uma dependência proibida e a IA sugere mais um teste.", "Calcular descontos por faixa de preço"],
    ["dependency", "Dependência proibida", "A CI encontra uma biblioteca na lista de restrições do projeto.", "Importar pedidos por planilha"],
    ["regression", "Possível regressão", "A IA identifica um risco para os cupons já aplicados.", "Recalcular total após alterar quantidades"],
    ["clarity", "Legibilidade", "A IA sugere um nome que explica melhor o cálculo.", "Revisar cálculo do frete"],
    ["duplicate", "Código duplicado", "A IA identifica duas rotinas com a mesma lógica.", "Padronizar validação de CPF"],
    ["build", "Erro de compilação", "A CI detecta uma referência a um arquivo que não existe.", "Reorganizar arquivos de pedidos"]
  ].map(([id, title, description, prTitle]) => ({ id, title, description, prTitle }));

  // O mesmo cenário pode ser apresentado em projetos com linguagens diferentes.
  const files = {
    api: ["PedidosController.cs", "Pedido.cs", "PedidoTests.cs", "Consultivo.csproj"],
    portal: ["carrinho.component.ts", "pedido.service.ts", "pedido.service.spec.ts", "package.json"],
    pedidos: ["PedidosController.java", "Pedido.java", "PedidoTest.java", "pom.xml"],
    mobile: ["carrinho.js", "pedido.js", "pedido.test.js", "package.json"]
  };

  function check(id, source, level, rule, title, detail, file = "", suggestion = "") {
    return { id, source, level, rule, title, detail, file, suggestion, resolution: null, reason: "", decision: "" };
  }

  function passed(source) {
    return source === "CI"
      ? check("ci-ok", source, "ok", "CI", "Verificações concluídas", "O projeto passou nas verificações de compilação, testes e dependências.")
      : check("ia-ok", source, "ok", "IA", "Revisão concluída", "A IA não encontrou divergências nos trechos alterados.");
  }

  function checksFor(project, scenario) {
    const [entry, logic, tests, manifest] = files[project];
    const backend = project === "api" || project === "pedidos";
    const layer = backend ? "controller" : "componente de tela";
    const target = backend ? "domínio" : "serviço de pedidos";
    const variants = {
      test: check("test", "CI", "blocked", "TEST-01", "Teste obrigatório falhou",
        "Em uma compra de R$ 500, o teste esperava R$ 500 e recebeu R$ 450. A promoção de 10% só vale acima de R$ 500.",
        tests + ":42", "Aplique o desconto apenas se o total for maior que R$ 500 e execute os testes novamente."),
      missing: check("missing", "IA", "warning", "TEST-02", "Falta testar o limite da promoção",
        "Os testes cobrem compras de R$ 400 e R$ 600. Nenhum verifica o valor exato em que a condição muda.",
        logic + ":24", "Inclua um teste para uma compra de R$ 500. O total deve continuar em R$ 500."),
      architecture: check("architecture", "IA", "blocked", "ARQ-01", "Cálculo fora da camada prevista",
        `A regra ARQ-01 exige que o ${target} calcule o desconto. A IA identificou esse cálculo no ${layer}. Outros fluxos podem deixar de aplicar a promoção.`,
        entry + ":28", `Mova o cálculo para o ${target} e use o resultado no ${layer}.`),
      format: check("format", "CI", "warning", "EST-01", "Indentação fora do padrão",
        "Esta linha usa dois espaços. O projeto adota quatro espaços por nível de indentação.",
        entry + ":19", "Ajuste o recuo da linha para quatro espaços."),
      business: check("business", "IA", "warning", "NEG-02", "Percentual de desconto divergente",
        "A documentação da campanha prevê 10% de desconto, mas o código passou a aplicar 15%.",
        logic + ":32", "Confirme se a campanha mudou. Se mudou, atualize a documentação e os testes."),
      offline: check("offline", "IA", "pending", "IA", "Revisão interrompida",
        "O serviço de IA não respondeu. A aprovação aguarda a conclusão desta análise.",
        "", "Tente executar a análise novamente."),
      dependency: check("dependency", "CI", "blocked", "DEP-01", "Dependência proibida",
        "A alteração inclui a biblioteca PlanilhaLegacy. O projeto restringe o uso dessa versão por falta de manutenção.",
        manifest + ":14", "Use a biblioteca de importação prevista pelo projeto ou solicite uma exceção com justificativa."),
      regression: check("regression", "IA", "warning", "REG-01", "O pedido pode perder o cupom",
        "O novo cálculo substitui o total sem considerar um cupom aplicado antes da mudança de quantidade.",
        logic + ":58", "Teste uma compra com cupom, altere a quantidade e confira se o desconto permanece."),
      clarity: check("clarity", "IA", "warning", "LEG-01", "Nome de variável pouco claro",
        "A variável “f” guarda o custo do frete. O nome dificulta a leitura do cálculo.",
        logic + ":37", "Use o nome “valorFrete” para explicitar o propósito da variável."),
      duplicate: check("duplicate", "IA", "warning", "LEG-02", "Validação de CPF duplicada",
        "As rotinas de cadastro e de edição repetem a mesma validação. Elas podem divergir após uma alteração.",
        entry + ":63", "Extraia a validação para uma função compartilhada e use-a nas duas rotinas."),
      build: check("build", "CI", "blocked", "BUILD-01", "Falha na compilação",
        "A referência ao arquivo de pedidos aponta para a pasta antiga. A compilação não encontrou o arquivo.",
        manifest + ":8", "Atualize o caminho do arquivo e execute a compilação novamente.")
    };
    const findings = scenario === "mixed" ? [variants.dependency, variants.missing] : [variants[scenario]];
    return ["CI", "IA"].map(source => findings.find(item => item?.source === source) || passed(source));
  }

  function status(pr, source) {
    const checks = source === "CI" || source === "IA"
      ? pr.checks.filter(c => c.source === source) : pr.checks;
    if (checks.some(c => c.level === "blocked" && c.resolution !== "accepted")) return "blocked";
    if (!checks.length || checks.some(c => c.level === "pending")) return "pending";
    if (checks.some(c => c.level === "warning" && c.resolution !== "ignored")) return "warning";
    return "approved";
  }

  function newSha(previous) {
    let sha;
    do { sha = Math.floor(Math.random() * 0x10000000).toString(16).padStart(7, "0"); } while (sha === previous);
    return sha;
  }

  function report(pr, time) {
    for (const c of pr.checks) {
      pr.history.push({ time, actor: "system", text: `${c.source} · ${c.title} (${pr.sha}).` });
    }
    if (status(pr) === "approved") {
      pr.history.push({ time, actor: "system", text: `PR aprovado automaticamente no commit ${pr.sha}.` });
    }
  }

  function create({ id, title, project, author, scenario }, time = Date.now()) {
    const example = scenarios.find(s => s.id === scenario);
    const owner = people.find(u => u.id === author);
    if (!example || !owner?.projects.includes(project) || owner.role !== "author") {
      throw new Error("Escolha um projeto, um solicitante e um cenário válidos.");
    }
    const name = title?.trim() || example.prTitle;
    const slug = name.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase()
      .replace(/[^a-z0-9]+/g, "-").slice(0, 50).replace(/^-|-$/g, "");
    const sha = newSha();
    const created = time - 12000;
    const pr = {
      id, title: name, project, author, branch: "feat/" + (slug || "pr-" + id),
      sha, created, updated: time, scenario, checks: checksFor(project, scenario),
      history: [{ time: created, actor: author, text: `Abriu o PR #${id} no commit ${sha}.` }]
    };
    report(pr, time);
    return pr;
  }

  function act(pr, action, actor, checkId, reason = "", time = Date.now()) {
    const user = people.find(u => u.id === actor);
    const owner = user?.role === "author" && pr.author === actor;
    const admin = user?.role === "admin" && pr.author !== actor;
    const allowed = action === "retry" ? admin || owner : ["accept", "reject"].includes(action) ? admin : owner;
    if (!user?.projects.includes(pr.project) || !allowed) throw new Error("Seu perfil não pode realizar esta ação neste PR.");

    const finding = pr.checks.find(c => c.id === checkId);
    const note = String(reason ?? "").trim();
    const record = (text, by = actor) => pr.history.push({ time, actor: by, text });
    const log = text => record(`${text} · ${finding.rule} (${pr.sha}).${note ? " " + note : ""}`);
    const previous = status(pr);

    if (action === "fix" || action === "commit") {
      const target = c => ["warning", "blocked"].includes(c.level) && (!checkId || c.id === checkId);
      if (action === "fix" && !pr.checks.some(target)) throw new Error("Escolha uma pendência para corrigir.");
      const before = pr.sha;
      pr.sha = newSha(before);
      // As decisões são específicas do commit. Os demais achados voltam a exigir uma decisão.
      pr.checks = pr.checks.map(c => action === "fix" && target(c) ? passed(c.source)
        : { ...c, resolution: null, reason: "", decision: "" });
      const change = action === "commit" ? "Novo commit" : finding ? "Correção de " + finding.rule : "Correção das pendências";
      record(`${change} em ${pr.sha}. Nova revisão sem as decisões de ${before}.`);
      report(pr, time);
    } else if (action === "retry") {
      if (!pr.checks.some(c => c.level === "pending")) throw new Error("Não há análise interrompida.");
      pr.checks = pr.checks.map(c => c.level === "pending" ? passed(c.source) : c);
      record(`Reiniciou a análise do commit ${pr.sha}.`);
      report(pr, time);
    } else if (action === "ignore" && finding?.level === "warning" && !finding.resolution) {
      finding.resolution = "ignored";
      finding.reason = note;
      log("Ignorou o aviso");
      record(`E-mail simulado ao líder técnico. ${user.name} ignorou “${finding.title}” no PR #${pr.id}, commit ${pr.sha}.`, "system");
    } else if (action === "request" && finding?.level === "blocked" && (!finding.resolution || finding.resolution === "rejected")) {
      if (!note) throw new Error("Informe o motivo do pedido de exceção.");
      finding.resolution = "requested";
      finding.reason = note;
      finding.decision = "";
      log("Solicitou uma exceção");
    } else if (["accept", "reject"].includes(action) && finding?.resolution === "requested") {
      const accept = action === "accept";
      finding.resolution = accept ? "accepted" : "rejected";
      finding.decision = note;
      log(accept ? "Aprovou a exceção" : "Recusou a exceção");
    } else {
      throw new Error("Essa ação não se aplica à revisão atual.");
    }

    if (["ignore", "accept"].includes(action) && previous !== "approved" && status(pr) === "approved") {
      record(`PR aprovado automaticamente no commit ${pr.sha}.`, "system");
    }
    pr.updated = time;
    return pr;
  }

  function seed() {
    const now = Date.now();
    const start = new Date(now).setHours(0, 0, 0, 0);
    const minute = 60000;
    // ID, projeto, responsável, cenário, minutos desde a última atualização e título opcional.
    const rows = [
      [42, "api", "ana", "architecture", 2],
      [41, "portal", "bruno", "missing", 12],
      [40, "pedidos", "ana", "clean", 28, "Atualizar status de entrega"],
      [39, "mobile", "bruno", "dependency", 45, "Importar catálogo de produtos"],
      [38, "api", "ana", "format", 72],
      [37, "portal", "bruno", "clean", 130, "Corrigir filtro de clientes ativos"],
      [36, "pedidos", "ana", "offline", 1440],
      [35, "mobile", "bruno", "regression", 1620],
      [34, "api", "ana", "mixed", 2880],
      [33, "portal", "bruno", "clean", 3060, "Exibir dados da última compra"],
      [32, "mobile", "ana", "clean", 4320, "Corrigir ordenação por data"],
      [31, "pedidos", "bruno", "dependency", 4490],
      [30, "api", "ana", "clarity", 5760],
      [29, "portal", "bruno", "duplicate", 7200],
      [28, "pedidos", "ana", "clean", 7380, "Consultar saldo do estoque"],
      [27, "api", "ana", "architecture", 8640, "Exibir desconto na consulta de pedidos"]
    ];
    const scale = Math.min(1, (now - start) / (131 * minute));
    return rows.map(([id, project, author, scenario, age, title]) => {
      const updated = now - Math.floor(age * minute * (age < 1440 ? scale : 1));
      const pr = create({ id, project, author, scenario, title }, updated);
      const event = (action, actor, checkId, reason) => act(pr, action, actor, checkId, reason, updated);
      if (id === 39 || id === 31) {
        event("request", author, "dependency", id === 39
          ? "O fornecedor ainda envia o catálogo no formato antigo. Peço uma exceção para esta última importação."
          : "Precisamos ler os pedidos do fornecedor antes da migração para o novo formato.");
      } else if (id === 29) {
        event("ignore", author, "duplicate", "A equipe vai unificar a validação no próximo ajuste do cadastro.");
      } else if (id === 27) {
        event("request", author, "architecture", "O domínio já calcula o desconto. O controller apenas exibe o valor.");
        event("accept", "rafa", "architecture", "Conferi o trecho. O cálculo permanece no domínio.");
      }
      return pr;
    });
  }

  window.ReviewModel = { projects, people, scenarios, seed, create, status, act };
})();
