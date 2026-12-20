namespace ReviewHub.Domain;

public enum ReviewState { Approved, Blocked, Warning, Pending }
public enum CheckSource { CI, IA }
public enum Resolution { Requested, Accepted, Rejected, Ignored }
public enum ReviewAction { Request, Accept, Reject, Ignore, Fix, Commit, Retry }
public enum EventKind { Review, Exception, Approval, Warning, Email, Commit }

public sealed class DomainException(string message) : Exception(message);

public sealed record ReviewActor(string Id, string Name, bool IsAdmin);

public sealed record ReviewEvent(
    DateTimeOffset At, string Actor, string Text, EventKind Kind, ReviewAction? Action = null);

public sealed record Finding(
    string Id,
    CheckSource Source,
    ReviewState Level,
    string Rule,
    string Title,
    string Detail,
    string? File = null,
    int? Line = null,
    string? Suggestion = null,
    Resolution? Resolution = null,
    string? Reason = null,
    string? Decision = null)
{
    internal Finding WithoutDecision() => this with { Resolution = null, Reason = null, Decision = null };
}

public sealed record Review(
    int Id,
    string ProjectId,
    string AuthorId,
    string Title,
    string Branch,
    string Target,
    string Sha,
    DateTimeOffset Updated,
    List<Finding> Checks,
    List<ReviewEvent> History,
    int? ExternalId = null,
    string? Url = null)
{
    public ReviewState State => Summarize([CiState, AiState]);
    public ReviewState CiState => StateFor(CheckSource.CI);
    public ReviewState AiState => StateFor(CheckSource.IA);
    public bool HasRequest => Checks.Any(check => check.Resolution == Resolution.Requested);

    private ReviewState StateFor(CheckSource source) =>
        Summarize(Checks.Where(check => check.Source == source).Select(EffectiveState));

    private static ReviewState EffectiveState(Finding check) => (check.Level, check.Resolution) switch
    {
        (ReviewState.Blocked, Resolution.Accepted) => ReviewState.Approved,
        (ReviewState.Warning, Resolution.Ignored) => ReviewState.Approved,
        _ => check.Level
    };

    // A ausência de resultado de uma das origens nunca libera o PR.
    private static ReviewState Summarize(IEnumerable<ReviewState> results)
    {
        HashSet<ReviewState> states = results.ToHashSet();
        if (states.Contains(ReviewState.Blocked)) return ReviewState.Blocked;
        if (states.Count == 0 || states.Contains(ReviewState.Pending)) return ReviewState.Pending;
        if (states.Contains(ReviewState.Warning)) return ReviewState.Warning;
        return ReviewState.Approved;
    }
}
