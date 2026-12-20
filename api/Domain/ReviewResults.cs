namespace ReviewHub.Domain;

internal static class ReviewResults
{
    internal static List<Finding> Validate(string sha, List<Finding> checks, List<Finding>? sameCommit = null)
    {
        if (string.IsNullOrWhiteSpace(sha))
        {
            throw new DomainException("Informe o identificador do commit.");
        }

        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
        List<Finding> results = [];
        foreach (Finding check in checks)
        {
            if (string.IsNullOrWhiteSpace(check.Id) || !ids.Add(check.Id))
            {
                throw new DomainException("Cada verificação precisa de um identificador único no PR.");
            }
            ValidateCheck(check);

            // Integrações não podem conceder exceções. Só o servidor pode reaproveitar uma
            // decisão anterior, para o mesmo commit e a mesma ocorrência sem alterações.
            Finding clean = check.WithoutDecision();
            Finding? previous = sameCommit?.Find(item => item.Id == clean.Id);
            results.Add(previous is not null && previous.WithoutDecision() == clean ? previous : clean);
        }
        return results;
    }

    private static void ValidateCheck(Finding check)
    {
        if (!Enum.IsDefined(check.Source) || !Enum.IsDefined(check.Level) ||
            string.IsNullOrWhiteSpace(check.Title) || string.IsNullOrWhiteSpace(check.Rule))
        {
            throw new DomainException("Verificação inválida. Confira a origem, o nível, a regra e o título.");
        }

        if (check is { Source: CheckSource.IA, Level: ReviewState.Blocked } &&
            (check.Rule != RuleIds.Architecture || string.IsNullOrWhiteSpace(check.File) || check.Line is not > 0))
        {
            throw new DomainException($"O bloqueio por IA exige a regra {RuleIds.Architecture}, arquivo e linha.");
        }
    }

    internal static void Record(Review current, Review? previous = null)
    {
        foreach (Finding check in current.Checks)
        {
            if (previous?.Checks.Contains(check) == true) continue;
            string location = check.File is null ? "" : $" · {check.File}";
            if (check.Line is not null) location += $":{check.Line}";
            string rule = check.Source.ToString() == check.Rule ? "" : $" · {check.Rule}";
            string text = $"{check.Source}{rule} · {check.Title}{location} ({current.Sha}).";
            current.History.Add(new ReviewEvent(current.Updated, ReviewWorkflow.SystemActor, text, EventKind.Review));
        }
        RecordApproval(current, previous);
    }

    internal static void RecordApproval(Review current, Review? previous)
    {
        if (current.State != ReviewState.Approved || previous?.State == ReviewState.Approved) return;

        string text = $"PR aprovado automaticamente no commit {current.Sha}.";
        current.History.Add(new ReviewEvent(current.Updated, ReviewWorkflow.SystemActor, text, EventKind.Approval));
    }
}
