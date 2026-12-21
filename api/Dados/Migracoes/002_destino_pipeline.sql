-- Relatórios anteriores à identificação da branch de destino continuam legíveis.
ALTER TABLE "Reports" ADD COLUMN "Target" text;
