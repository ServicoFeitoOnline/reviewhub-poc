-- Carga exclusiva de desenvolvimento. CargaLocal.cs fornece os parâmetros JSON
-- e InicializacaoBanco.cs garante que a carga inteira rode apenas na primeira inicialização.
INSERT INTO "Accounts" ("Id", "Name", "Email", "Role", "AllProjects", "ProjectIds", "Active", "Stamp", "Local")
VALUES
    ('lucas',  'Lucas Mendes', 'lucas@reviewhub.local',  'Admin',   true,  ARRAY[]::text[], true, gen_random_uuid(), true),
    ('ana',    'Ana Martins',  'ana@reviewhub.local',    'Author',  true,  ARRAY[]::text[], true, gen_random_uuid(), true),
    ('bruno',  'Bruno Costa',  'bruno@reviewhub.local',  'Author',  true,  ARRAY[]::text[], true, gen_random_uuid(), true),
    ('gestor', 'Marina Alves', 'gestor@reviewhub.local', 'Manager', true,  ARRAY[]::text[], true, gen_random_uuid(), true),
    ('rafa',   'Rafael Souza', 'rafa@reviewhub.local',   'Admin',   false, ARRAY['api'],    true, gen_random_uuid(), true);

INSERT INTO "Projects" ("Id", "Name", "Tech", "Platform", "Repository", "Pipeline", "LeadEmail", "Local", "Version")
VALUES
    ('api',     'API do Consultivo', 'C# / .NET',   'GitLab',    'consultivo/api',     'GitLab CI',           'lucas@reviewhub.local', true, gen_random_uuid()),
    ('portal',  'Portal do Cliente', 'Angular',     'Bitbucket', 'atendimento/portal', 'Bitbucket Pipelines', 'lucas@reviewhub.local', true, gen_random_uuid()),
    ('pedidos', 'Serviço de Pedidos', 'Java',       'GitLab',    'loja/pedidos',       'Jenkins',             'lucas@reviewhub.local', true, gen_random_uuid()),
    ('mobile',  'App de Vendas',     'JavaScript',  'Bitbucket', 'loja/app-vendas',    'Bitbucket Pipelines', 'lucas@reviewhub.local', true, gen_random_uuid());

INSERT INTO "ProjectRule" ("ProjectId", "Code", "Description", "Enabled")
SELECT p."Id", r."Code", r."Description", true
FROM "Projects" AS p
CROSS JOIN jsonb_to_recordset(CAST(@rules AS jsonb)) AS r("Code" text, "Description" text)
WHERE p."Local";

INSERT INTO "Reviews" ("Id", "ProjectId", "AuthorId", "Version", "Value")
SELECT "Id", "ProjectId", "AuthorId", "Version", "Value"
FROM jsonb_to_recordset(CAST(@reviews AS jsonb)) AS r(
    "Id" integer, "ProjectId" text, "AuthorId" text, "Version" integer, "Value" jsonb
);

-- Os PRs de exemplo têm números fixos. Reserve os próximos números para novas revisões.
SELECT setval('review_ids', MAX("Id")) FROM "Reviews";
