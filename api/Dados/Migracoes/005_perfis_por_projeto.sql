-- Os vínculos existentes continuam usando o perfil da conta até a próxima edição.
ALTER TABLE "Accounts"
    ADD COLUMN "ProjectRoles" jsonb NOT NULL DEFAULT '{}'::jsonb,
    ADD CONSTRAINT "CK_Accounts_ProjectRoles" CHECK (jsonb_typeof("ProjectRoles") = 'object');
