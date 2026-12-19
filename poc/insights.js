(function () {
  "use strict";

  const model = window.ReviewModel;
  const roles = {
    author: ["Solicitante", "git-pull-request", "Acompanha os próprios PRs, resolve ou ignora avisos e solicita exceções."],
    admin: ["Administrador", "shield-check", "Analisa os PRs dos projetos que administra e aprova ou recusa pedidos de exceção."],
    manager: ["Gestora global", "chart-column", "Tem acesso de leitura aos PRs, ao histórico e aos indicadores de todos os projetos."]
  };
  const states = {
    approved: ["Aprovados", "#14a574"],
    warning: ["Com avisos", "#ea991b"],
    blocked: ["Bloqueados", "#ee5164"],
    pending: ["Em análise", "#85718e"]
  };
  const label = (glyph, title) => `<h2 class="ins-label">${icon(glyph, 18)}${h(title)}</h2>`;
  const note = text => `<p class="ins-note">${icon("info", 17)}<span>${h(text)}</span></p>`;
  const option = (value, label) => `<option value="${h(value)}">${h(label)}</option>`;
  const dropdown = (name, title, options) => `<label class="ins-select"><select name="${name}" aria-label="${title}">
    ${options.map(([value, text]) => option(value, text)).join("")}
  </select>${icon("chevron-down", 15)}</label>`;
  const empty = text => `<div class="ins-empty">${icon("search-x", 26)}<strong>${h(text)}</strong>
    <button type="button" class="btn secondary" data-ins-reset>Limpar filtros</button></div>`;

  function profiles(who, scope) {
    const cards = Object.entries(roles).map(([key, [name, glyph, summary]]) => `
      <div class="card ins-role ins-${key}">
        <span class="ins-square">${icon(glyph, 21)}</span>
        <h2>${name}</h2><p>${summary}</p>
      </div>`).join("");
    const projects = model.projects.filter(p => who.projects.includes(p.id) && (!scope || p.id === scope));
    const members = model.people.map(person => {
      const own = person.id === who.id;
      if (!own && who.role === "author") return "";
      const shared = projects.filter(p => person.projects.includes(p.id));
      if (!shared.length) return "";
      const access = shared.length === model.projects.length
        ? "Todos os projetos" : shared.map(p => p.name).join(", ");
      return `<div class="ins-member">
        <div class="inline">${monogram(person, true)}<strong>${h(person.name)}</strong>
          ${own ? '<span class="ins-current">Você</span>' : ""}
        </div>
        <span class="inline ins-permission">${icon(roles[person.role][1], 16)}${roles[person.role][0]}</span>
        <span class="inline ins-faded">${icon(shared.length > 1 ? "layers" : "folder", 16)}${h(access)}</span>
      </div>`;
    }).join("");
    return heading("Perfis de acesso", "Permissões de revisão e acesso aos projetos da equipe.") +
      `<div class="ins-role-grid">${cards}</div>
       <section class="card ins-box">
         <div class="ins-pad">${who.role === "author" ? label("user-round", "Meu acesso") : label("users", "Acessos da equipe")}</div>
         <div class="ins-member ins-head"><span>Usuário</span><span>Perfil</span><span>Projetos</span></div>
         ${members}
       </section>`;
  }

  function rules(who, scope) {
    const list = [];
    const projectId = scope || who.projects[0];
    const checks = {
      build: "Compilação do projeto",
      test: "Testes obrigatórios",
      dependency: "Dependências proibidas",
      format: "Padrão de indentação",
      architecture: "Responsabilidade de cada camada",
      missing: "Cobertura dos cenários de teste",
      business: "Regras de negócio documentadas",
      regression: "Risco de regressão",
      clarity: "Clareza dos nomes",
      duplicate: "Duplicação de código",
      offline: "Conclusão da análise"
    };
    for (const [scenario, title] of Object.entries(checks)) {
      const items = model.checksFor(projectId, scenario);
      const c = items.find(c => c.level !== "ok");
      const effect = { blocked: "Bloqueio", warning: "Aviso", pending: "Pendente" }[c.level];
      const glyph = { blocked: "octagon-x", warning: "triangle-alert", pending: "clock-3" }[c.level];
      list.push(`<details class="ins-rule" data-ins-origin="${c.source}">
        <summary>
          <span class="ins-source">${icon(c.source === "CI" ? "workflow" : "file-search", 16)} ${c.source}</span>
          <span class="ins-rule-name"><strong>${h(title)}</strong>${c.rule !== c.source ? `<span>${h(c.rule)}</span>` : ""}</span>
          <span class="ins-tag ins-${c.level}">${icon(glyph, 14)} ${effect}</span>
          ${icon("chevron-down", 16)}
        </summary>
        <div class="ins-explain">
          <p><strong>Ocorrência</strong>${h(c.detail)}</p>
          <p><strong>Ação recomendada</strong>${h(c.suggestion)}</p>
        </div>
      </details>`);
    }
    return heading("Regras de revisão", "Como a CI e a IA avaliam as mudanças antes da aprovação dos PRs.") +
      `<section class="card ins-box">
        <div class="ins-toolbar">${label("list-checks", "Verificações da CI e da IA")}
          ${dropdown("origin", "Origem da revisão", [["", "Todas as origens"], ["CI", "CI"], ["IA", "IA"]])}
        </div>
        ${list.join("")}
      </section>
      ${note("A IA só pode bloquear por uma regra obrigatória de arquitetura e deve indicar o trecho que a viola. Uma análise incompleta mantém o PR pendente.")}`;
  }

  const normalize = value => value.toLowerCase().normalize("NFD").replace(/[\u0300-\u036f]/g, "");
  function historyPage() {
    return heading("Histórico", "Revisões, decisões e notificações dos projetos selecionados.") +
      `<section class="card ins-box">
        <div class="ins-toolbar">
          <label class="ins-search">${icon("search", 17)}
            <input type="search" name="query" placeholder="PR, commit, projeto ou pessoa" aria-label="Buscar eventos">
          </label>
          ${dropdown("events", "Tipo de evento", [["", "Todos os eventos"], ["review", "Revisões e commits"], ["exception", "Exceções"], ["email", "E-mails"], ["approval", "Aprovações de PR"], ["warning", "Avisos ignorados"]])}
        </div>
        <div data-ins-results>${results({})}</div>
      </section>`;
  }

  function eventCategory(text) {
    if (text.startsWith("E-mail")) return "email";
    if (/^(Solicitou uma|Aprovou a|Recusou a) exceção/.test(text)) return "exception";
    if (text.startsWith("PR aprovado automaticamente")) return "approval";
    if (text.startsWith("Ignorou o aviso")) return "warning";
    return "review";
  }

  function historyResults(rows, filters, limit) {
    const query = normalize(filters.query || "").trim();
    const selected = rows.flatMap(pr => pr.history.map((event, index) => ({ pr, event, index })))
      .filter(({ pr, event }) => {
        if (filters.events && filters.events !== eventCategory(event.text)) return false;
        const actor = event.actor === "system" ? "Sistema" : user(event.actor).name;
        return normalize(`#${pr.id} ${pr.title} ${project(pr.project).name} ${user(pr.author).name} ${actor} ${event.text}`).includes(query);
      })
      .sort((a, b) => b.event.time - a.event.time || b.pr.id - a.pr.id || b.index - a.index);
    if (!selected.length) return empty("Nenhum evento neste filtro");
    const events = selected.slice(0, limit).map(({ pr, event }) => {
      const person = event.actor === "system" ? null : user(event.actor);
      const category = eventCategory(event.text);
      const glyph = { approval: "circle-check", email: "mail", exception: "shield-alert", warning: "triangle-alert",
        review: event.text.startsWith("IA") ? "file-search" : "workflow" }[category];
      const avatar = person ? monogram(person, true) : `<span class="ins-auto ins-${category}">${icon(glyph, 16)}</span>`;
      return `<button type="button" class="ins-event" data-action="open-history" data-id="${pr.id}">
        ${avatar}
        <span class="ins-event-copy">
          <span><strong>${person ? h(person.name) : "Sistema"}</strong> <span class="ins-faded">em</span> <b>#${pr.id}</b> ${h(pr.title)}</span>
          <span>${h(event.text)}</span>
        </span>
        <span class="ins-event-meta">${h(fmtDate(event.time, true))}<span>${h(project(pr.project).name)}</span></span>
        ${icon("chevron-right", 16)}
      </button>`;
    }).join("");
    return events + (selected.length > limit
      ? `<div class="ins-more"><button type="button" class="btn secondary" data-ins-more>Mostrar mais ${icon("chevron-down", 15)}</button></div>` : "");
  }

  function metricsPage(who, scope) {
    const projects = model.projects.filter(p => who.projects.includes(p.id) && (!scope || p.id === scope));
    const values = field => Array.from(new Set(projects.map(p => p[field]))).map(value => [value, value]);
    return heading("Indicadores", "Situação dos PRs com atividade no período selecionado.") +
      `<div class="ins-toolbar ins-filterbar">
        ${dropdown("platform", "Plataforma", [["", "Todas as plataformas"], ...values("platform")])}
        ${dropdown("pipeline", "Local da pipeline", [["", "Todas as pipelines"], ...values("pipeline")])}
        ${dropdown("period", "Período", [["", "Todo o período"], ["1", "Hoje"], ["7", "Últimos 7 dias"], ["30", "Últimos 30 dias"]])}
      </div>
      <div data-ins-results>${results({})}</div>`;
  }

  function duration(ms) {
    const seconds = Math.round(ms / 1000);
    if (seconds < 60) return `${seconds} s`;
    if (seconds < 3600) return `${Math.floor(seconds / 60)} min ${seconds % 60} s`;
    return `${Math.floor(seconds / 3600)} h ${Math.floor(seconds % 3600 / 60)} min`;
  }

  function metricsResults(rows, filters) {
    const cutoff = new Date();
    cutoff.setHours(0, 0, 0, 0);
    cutoff.setDate(cutoff.getDate() - Number(filters.period || 1) + 1);
    const prs = rows.filter(pr => {
      const proj = project(pr.project);
      return (!filters.pipeline || filters.pipeline === proj.pipeline) &&
        (!filters.platform || filters.platform === proj.platform) && (!filters.period || pr.updated >= cutoff.getTime());
    });
    if (!prs.length) return empty("Nenhum PR neste filtro");
    const count = (list, state) => list.filter(p => model.status(p) === state).length;
    const events = prs.flatMap(pr => pr.history);
    const approved = prs.filter(pr => model.status(pr) === "approved");
    const average = approved.length
      ? duration(approved.reduce((sum, pr) => sum + (pr.updated - pr.created), 0) / approved.length)
      : "—";
    const kpis = [
      ["git-pull-request", "PRs no período", prs.length],
      ["timer", "Tempo médio até aprovação", average],
      ["triangle-alert", "Avisos ignorados", events.filter(e => eventCategory(e.text) === "warning").length],
      ["shield-check", "Exceções aprovadas", events.filter(e => e.text.startsWith("Aprovou a exceção")).length]
    ].map(([glyph, title, total]) => `<div class="card ins-metric">
      <span class="inline">${icon(glyph, 17)}${title}</span><strong>${total}</strong>
    </div>`).join("");

    let start = 0;
    const segments = [];
    const legend = Object.entries(states).map(([state, [title, color]]) => {
      const amount = count(prs, state);
      const percent = 100 * amount / prs.length;
      if (amount) segments.push(`${color} ${start}% ${start + percent}%`);
      start += percent;
      return `<div class="ins-legend"><i style="background:${color}"></i>${title}<strong>${amount}</strong></div>`;
    }).join("");

    const projects = model.projects.map(p => {
      const list = prs.filter(pr => pr.project === p.id);
      if (!list.length) return "";
      const stats = Object.keys(states).map(state => `<span>${count(list, state)}</span>`).join("");
      return `<button class="ins-project" type="button" data-action="project" data-id="${p.id}">
        <span><strong>${h(p.name)}</strong><small>${h(p.platform)} · ${h(p.pipeline)}</small></span>
        ${stats}<strong>${list.length}</strong>${icon("chevron-right", 15)}
      </button>`;
    }).join("");

    return `<div class="ins-kpis">${kpis}</div>
      <div class="ins-breakdown">
        <section class="card ins-box ins-distribution">
          ${label("chart-column", "Situação dos PRs")}
          <div class="ins-ring" style="background:conic-gradient(${segments.join(",")})">
            <div><strong>${Math.round(100 * approved.length / prs.length)}%</strong><span>aprovados</span></div>
          </div>${legend}
        </section>
        <section class="card ins-box ins-table">
          <div class="ins-pad">${label("layers", "Revisões por projeto")}</div>
          <div class="ins-hscroll">
            <div class="ins-head ins-project"><span>Projeto e pipeline</span><span>Aprov.</span><span>Avisos</span><span>Bloq.</span><span>Pend.</span><span>Total</span><span></span></div>
            ${projects}
          </div>
        </section>
      </div>${note("O tempo médio considera os PRs aprovados, da abertura à aprovação. Os avisos ignorados e as exceções vêm do histórico dos PRs selecionados.")}`;
  }

  let activeRows = [], activeView, limit;
  function results(filters) {
    return activeView === "metrics" ? metricsResults(activeRows, filters) : historyResults(activeRows, filters, limit);
  }
  function update(section) {
    if (activeView === "rules") {
      const origin = section.querySelector("[name=origin]").value;
      section.querySelectorAll("[data-ins-origin]").forEach(item => {
        item.hidden = Boolean(origin && item.dataset.insOrigin !== origin);
      });
      return;
    }
    const filters = {};
    section.querySelectorAll("select, input").forEach(field => { filters[field.name] = field.value; });
    section.querySelector("[data-ins-results]").innerHTML = results(filters);
  }
  function filter(event) {
    const section = event.target.closest(".ins-page");
    if (!section || !event.target.matches("input,select")) return;
    limit = 20;
    update(section);
  }
  document.addEventListener("change", filter);
  document.addEventListener("input", event => {
    if (event.target.matches("input[type=search]")) filter(event);
  });
  document.addEventListener("click", event => {
    const section = event.target.closest(".ins-page");
    if (!section) return;
    if (event.target.closest("[data-ins-more]")) limit += 20;
    else if (event.target.closest("[data-ins-reset]")) {
      section.querySelectorAll("input,select").forEach(field => { field.value = ""; });
      limit = 20;
    } else return;
    update(section);
  });

  window.insights = function ({ view, rows, who, scope }) {
    activeRows = rows;
    activeView = view;
    limit = 20;
    let content;
    if (view === "roles") content = profiles(who, scope);
    else if (view === "rules") content = rules(who, scope);
    else content = view === "metrics" ? metricsPage(who, scope) : historyPage();
    return `<div class="ins-page">${content}</div>`;
  };
})();
