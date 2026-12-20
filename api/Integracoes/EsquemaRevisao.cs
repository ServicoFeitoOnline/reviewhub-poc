using System.Text.Json;
using ReviewHub.Dominio;
using ReviewHub.DTOs;

namespace ReviewHub.Integracoes;

internal static class EsquemaRevisao
{
    private const int LimiteOcorrencias = 20;
    private const int LimiteTitulo = 180;
    private const int LimiteExplicacao = 1500;
    private static readonly string[] CamposRelatorio = ["complete", "findings"];
    private static readonly string[] CamposOcorrencia = ["rule", "anchor", "title", "detail", "suggestion"];

    // Estes nomes fazem parte do contrato JSON enviado à OpenAI.
    internal static readonly object Formato = new
    {
        type = "json_schema",
        name = "review",
        strict = true,
        schema = new
        {
            type = "object",
            additionalProperties = false,
            required = CamposRelatorio,
            properties = new
            {
                complete = new { type = "boolean" },
                findings = new
                {
                    type = "array",
                    maxItems = LimiteOcorrencias,
                    items = new
                    {
                        type = "object",
                        additionalProperties = false,
                        required = CamposOcorrencia,
                        properties = new
                        {
                            rule = new { type = "string" },
                            anchor = new { type = "integer" },
                            title = new { type = "string" },
                            detail = new { type = "string" },
                            suggestion = new { type = "string" }
                        }
                    }
                }
            }
        }
    };

    internal static List<Verificacao> Validar(
        JsonElement relatorio,
        DiffRevisao alteracoes,
        IReadOnlyList<InstrucaoRevisaoDTO> regras)
    {
        JsonElement ocorrencias = relatorio.Campo("findings");
        if (relatorio.Campo("complete").ValueKind != JsonValueKind.True ||
            relatorio.EnumerateObject().Count() != CamposRelatorio.Length ||
            ocorrencias.ValueKind != JsonValueKind.Array || ocorrencias.GetArrayLength() > LimiteOcorrencias)
        {
            throw new IntegracaoException("A IA retornou uma revisão parcial ou fora do formato esperado.");
        }

        List<Verificacao> resultado = [];
        HashSet<(string Codigo, int Marcador)> ocorrenciasUnicas = [];
        foreach (JsonElement item in ocorrencias.Itens())
        {
            string codigo = item.Texto("rule");
            int marcador = item.NumeroPositivo("anchor");
            InstrucaoRevisaoDTO? regra = regras.FirstOrDefault(candidata => candidata.Codigo == codigo);
            if (regra is null || !ocorrenciasUnicas.Add((codigo, marcador)) ||
                item.EnumerateObject().Count() != CamposOcorrencia.Length)
            {
                throw new IntegracaoException("A revisão contém uma ocorrência duplicada ou uma regra inválida.");
            }
            LocalCodigo local = alteracoes.Localizar(marcador);
            EstadoRevisao nivel = regra.Bloqueante && codigo == CodigosRegra.Arquitetura
                ? EstadoRevisao.Bloqueado
                : EstadoRevisao.Aviso;

            resultado.Add(new Verificacao($"ai-{resultado.Count + 1}", OrigemVerificacao.IA, nivel, codigo,
                LerDescricao(item, "title", LimiteTitulo),
                LerDescricao(item, "detail", LimiteExplicacao),
                local.Caminho, local.Linha, LerDescricao(item, "suggestion", LimiteExplicacao)));
        }

        if (resultado.Count == 0)
        {
            resultado.Add(new Verificacao("ai-ok", OrigemVerificacao.IA, EstadoRevisao.Aprovado, "IA",
                "Revisão concluída", "A IA não identificou divergências em relação às regras do projeto."));
        }
        return resultado;
    }

    private static string LerDescricao(JsonElement item, string campo, int limite)
    {
        string valor = item.Texto(campo).Trim();
        if (valor.Length > limite)
        {
            throw new IntegracaoException("Uma das descrições da revisão ultrapassou o limite permitido.");
        }
        return valor;
    }
}
