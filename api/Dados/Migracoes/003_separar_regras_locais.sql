-- Preserva a carga local e instruções já personalizadas por administradores.
UPDATE "ProjectRule" AS regra
SET "Enabled" = false,
    "Description" = CASE regra."Code"
        WHEN 'ARQ-01' THEN 'Descreva as responsabilidades das camadas e as dependências proibidas neste projeto.'
        WHEN 'NEG-02' THEN 'Descreva a regra de negócio do projeto, os casos de aplicação e o resultado esperado.'
    END
FROM "Projects" AS projeto
WHERE projeto."Id" = regra."ProjectId"
  AND NOT projeto."Local"
  AND (regra."Code", regra."Description") IN (
      ('ARQ-01', 'O cálculo de desconto deve ficar no domínio ou no serviço de pedidos. Não calcule descontos no controller ou na tela.'),
      ('NEG-02', 'Verifique se o percentual de desconto corresponde à campanha vigente. Em caso de dúvida, peça confirmação.')
  );
