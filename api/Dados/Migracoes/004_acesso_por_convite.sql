-- A partir daqui, uma conta sem senha também pode estar aguardando o primeiro acesso.
ALTER TABLE "Accounts"
    ADD COLUMN "Local" boolean NOT NULL DEFAULT false,
    ADD COLUMN "PasswordLinkHash" bytea,
    ADD COLUMN "PasswordLinkExpiresAt" timestamp with time zone;

UPDATE "Accounts" SET "Local" = true WHERE "PasswordHash" IS NULL;

CREATE UNIQUE INDEX "IX_Accounts_PasswordLinkHash" ON "Accounts" ("PasswordLinkHash")
    WHERE "PasswordLinkHash" IS NOT NULL;
