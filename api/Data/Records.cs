using ReviewHub.Domain;

namespace ReviewHub.Data;

public sealed class ReviewRecord
{
    public int Id { get; private set; }
    public string ProjectId { get; private set; } = "";
    public string AuthorId { get; private set; } = "";
    public int? ExternalId { get; private set; }
    public int Version { get; private set; }
    public long? AppliedRun { get; set; }
    public Review Value { get; private set; } = null!;

    private ReviewRecord() { }

    public ReviewRecord(Review initial)
    {
        Id = initial.Id;
        ProjectId = initial.ProjectId;
        AuthorId = initial.AuthorId;
        ExternalId = initial.ExternalId;
        Update(initial);
    }

    public void Update(Review review)
    {
        if (review.Id != Id || review.ProjectId != ProjectId || review.AuthorId != AuthorId || review.ExternalId != ExternalId)
            throw new InvalidOperationException("A identidade do PR não pode ser alterada.");

        Value = review;
        Version++;
    }
}

public sealed class PipelineReport
{
    public required string ProjectId { get; init; }
    public required int ExternalId { get; init; }
    public required string Sha { get; init; }
    public required List<Finding> Checks { get; set; }
    public List<string> RelatedTests { get; set; } = [];
    public long TestContextRun { get; set; }
    public long Run { get; set; }
}

public enum TaskType { Sync, Analyze, Status, Email }
public enum DeliveryState { Waiting, Delivered, Failed, Local, Superseded }

public sealed class DeliveryJob
{
    public long Id { get; private set; }
    public required TaskType Kind { get; init; }
    public required string ProjectId { get; init; }
    public int? ReviewId { get; init; }
    public int? ExternalId { get; init; }
    public string? Sha { get; init; }
    public string? Recipient { get; init; }
    public string? Body { get; init; }
    public DeliveryState State { get; set; }
    public int Attempts { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedUtc { get; init; } = DateTime.UtcNow;
    public DateTime DueUtc { get; set; } = DateTime.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();

    public static DeliveryJob ForReview(Review review, TaskType kind) => new()
    {
        Kind = kind, ProjectId = review.ProjectId, ReviewId = review.Id, Sha = review.Sha, ExternalId = review.ExternalId
    };

    public static DeliveryJob Sync(string projectId, int externalId) => new()
    {
        Kind = TaskType.Sync, ProjectId = projectId, ExternalId = externalId
    };
}
