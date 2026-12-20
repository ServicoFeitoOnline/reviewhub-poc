using System.Text.Json;
using ReviewHub.Domain;

namespace ReviewHub.Integrations;

internal static class ReviewSchema
{
    private const int MaximumFindings = 20;
    private const int MaximumTitleLength = 180;
    private const int MaximumExplanationLength = 1500;
    private static readonly string[] ReportFields = ["complete", "findings"];
    private static readonly string[] FindingFields = ["rule", "anchor", "title", "detail", "suggestion"];

    internal static readonly object Format = new
    {
        type = "json_schema",
        name = "review",
        strict = true,
        schema = new
        {
            type = "object",
            additionalProperties = false,
            required = ReportFields,
            properties = new
            {
                complete = new { type = "boolean" },
                findings = new
                {
                    type = "array",
                    maxItems = MaximumFindings,
                    items = new
                    {
                        type = "object",
                        additionalProperties = false,
                        required = FindingFields,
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

    internal static List<Finding> Validate(
        JsonElement report,
        ReviewPatch patch,
        IReadOnlyList<ReviewInstruction> rules)
    {
        JsonElement findings = report.Field("findings");
        if (report.Field("complete").ValueKind != JsonValueKind.True ||
            report.EnumerateObject().Count() != ReportFields.Length ||
            findings.ValueKind != JsonValueKind.Array || findings.GetArrayLength() > MaximumFindings)
        {
            throw new ProviderException("A IA retornou uma revisão parcial ou fora do formato esperado.");
        }

        List<Finding> result = [];
        HashSet<(string Code, int Anchor)> seen = [];
        foreach (JsonElement item in findings.Items())
        {
            string code = item.Text("rule");
            int anchor = item.PositiveNumber("anchor");
            ReviewInstruction? rule = rules.FirstOrDefault(candidate => candidate.Code == code);
            if (rule is null || !seen.Add((code, anchor)) || item.EnumerateObject().Count() != FindingFields.Length)
            {
                throw new ProviderException("A revisão contém uma ocorrência duplicada ou uma regra inválida.");
            }
            CodeLocation location = patch.Locate(anchor);
            ReviewState level = rule.Blocking && code == RuleIds.Architecture
                ? ReviewState.Blocked
                : ReviewState.Warning;

            result.Add(new Finding($"ai-{result.Count + 1}", CheckSource.IA, level, code,
                Description(item, "title", MaximumTitleLength),
                Description(item, "detail", MaximumExplanationLength),
                location.Path, location.Line, Description(item, "suggestion", MaximumExplanationLength)));
        }

        if (result.Count == 0)
        {
            result.Add(new Finding("ai-ok", CheckSource.IA, ReviewState.Approved, "IA",
                "Revisão concluída", "A IA não identificou divergências em relação às regras do projeto."));
        }
        return result;
    }

    private static string Description(JsonElement item, string field, int limit)
    {
        string value = item.Text(field).Trim();
        if (value.Length > limit)
        {
            throw new ProviderException("Uma das descrições da revisão ultrapassou o limite permitido.");
        }
        return value;
    }
}
