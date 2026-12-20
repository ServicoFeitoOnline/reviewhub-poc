using ReviewHub.Domain;

namespace ReviewHub.Data;

public enum Role { Admin, Author, Manager }

public sealed class Account
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public Role Role { get; set; }
    public bool AllProjects { get; set; }
    public List<string> ProjectIds { get; set; } = [];
    public bool Active { get; set; } = true;
    public string? PasswordHash { get; set; }
    public string? GitLab { get; set; }
    public string? Bitbucket { get; set; }
    public Guid Stamp { get; set; } = Guid.NewGuid();
    public DateTimeOffset? ReadThrough { get; set; }

    public bool IsOwner => Active && Role == Role.Admin && AllProjects;
    public bool HasAccess(string projectId) => Active && (AllProjects || ProjectIds.Contains(projectId));
    public bool CanManage(string projectId) => Role == Role.Admin && HasAccess(projectId);
    public bool MaySee(Review review) =>
        HasAccess(review.ProjectId) && (Role != Role.Author || Id == review.AuthorId);

    public ReviewActor Actor => new(Id, Name, Role == Role.Admin);
}
