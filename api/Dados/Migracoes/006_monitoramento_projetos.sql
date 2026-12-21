ALTER TABLE "Projects"
    ADD COLUMN "Monitoring" boolean NOT NULL DEFAULT false,
    ADD COLUMN "CommentOnGitLab" boolean NOT NULL DEFAULT false,
    ADD COLUMN "ApproveOnGitLab" boolean NOT NULL DEFAULT false;

UPDATE "Projects" SET "Monitoring" = true WHERE NOT "Local" AND "Repository" <> '';

-- Cadastros sem vínculo e a carga de desenvolvimento não reservam um repositório real.
DROP INDEX "IX_Projects_Platform_Repository";
CREATE UNIQUE INDEX "IX_Projects_Platform_Repository"
    ON "Projects" ("Platform", "Repository")
    WHERE NOT "Local" AND "Repository" <> '';
