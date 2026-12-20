using Microsoft.EntityFrameworkCore;
using ReviewHub.Access;
using ReviewHub.Data;
using ReviewHub.Domain;
using ReviewHub.Integrations;

namespace ReviewHub.Reviews;

public sealed class WorkspaceQuery(ReviewDb db, Session session, IRepositoryGateway gateway, ICodeReviewer ai,
    IConfiguration configuration, RunMode mode)
{
    private const int JobLimit = 50;
    private Account User => session.Current;

    public async Task<IResult> Read(CancellationToken token)
    {
        List<Project> projects = await db.Projects.AsNoTracking().Include(p => p.Rules)
            .Where(p => User.AllProjects || User.ProjectIds.Contains(p.Id)).OrderBy(p => p.Name).ToListAsync(token);
        string[] allowed = projects.Select(p => p.Id).ToArray();
        List<ReviewRecord> rows = await db.Reviews.AsNoTracking()
            .Where(row => allowed.Contains(row.ProjectId) && (User.Role != Role.Author || row.AuthorId == User.Id))
            .ToListAsync(token);
        Dictionary<string, Account> people = await db.Accounts.AsNoTracking().ToDictionaryAsync(a => a.Id, token);
        List<DeliveryJob> jobs = User.Role == Role.Admin
            ? await db.Deliveries.AsNoTracking().Where(j => allowed.Contains(j.ProjectId))
                .OrderByDescending(j => j.State == DeliveryState.Failed).ThenByDescending(j => j.Id)
                .Take(JobLimit).ToListAsync(token) : [];

        return Results.Ok(new
        {
            User = new { User.Id, User.Name, User.Role, User.IsOwner, User.ReadThrough },
            Projects = projects.Select(ProjectView),
            Reviews = rows.OrderByDescending(row => row.Value.Updated).Select(row => ReviewView(row, people)),
            Accounts = people.Values.Where(person => CanList(person, allowed)).OrderBy(a => a.Name)
                .Select(person => AccountView(person, allowed)),
            Branches = LocalReviews.Branches.Where(branch => mode.Local && User.Role != Role.Manager &&
                (User.Role == Role.Admin || branch.AuthorId == User.Id) &&
                people.TryGetValue(branch.AuthorId, out Account? author) && author.Active && author.Role != Role.Manager)
                .Select(branch => new { branch.Branch, branch.Title, branch.AuthorId, AuthorName = people[branch.AuthorId].Name }),
            Jobs = jobs.Select(job => new
            {
                job.Id, job.Kind, job.State, job.ProjectId, job.ReviewId, job.ExternalId, job.Attempts, job.Error,
                CreatedUtc = DateTime.SpecifyKind(job.CreatedUtc, DateTimeKind.Utc)
            })
        });
    }

    private bool CanList(Account person, string[] allowed) =>
        person.Id == User.Id || User.IsOwner ||
        (User.Role != Role.Author && person.Active && allowed.Any(person.HasAccess));

    private object AccountView(Account person, string[] allowed) => new
    {
        person.Id, person.Name, person.Role, person.Active,
        AllProjects = person.AllProjects && User.AllProjects,
        ProjectIds = allowed.Where(id => person.AllProjects || person.ProjectIds.Contains(id)),
        Email = User.IsOwner ? person.Email : null,
        GitLab = User.IsOwner ? person.GitLab : null,
        Bitbucket = User.IsOwner ? person.Bitbucket : null,
        Stamp = User.IsOwner ? person.Stamp : (Guid?)null,
        Local = mode.Local && person.PasswordHash is null
    };

    private object ProjectView(Project project)
    {
        bool admin = User.CanManage(project.Id);
        return new
        {
            project.Id, project.Name, project.Platform, project.Repository, project.Pipeline,
            project.Tech, project.Local, project.Version, CanAdmin = admin,
            LeadEmail = admin ? project.LeadEmail : null,
            Connections = !admin || project.Local ? null : new
            {
                Repository = gateway.IsConfigured(project.Target),
                Ai = ai.IsConfigured,
                Pipeline = Hooks.HasCiKey(configuration, project.Id),
                Email = Delivery.Mailer.Configured(configuration)
            },
            Rules = project.Rules.OrderBy(rule => rule.Code).Select(rule => new
            {
                rule.Code, rule.Definition.Title, Source = rule.Definition.Source.ToString(), rule.Definition.Blocking,
                rule.Enabled, rule.Description
            })
        };
    }

    private object ReviewView(ReviewRecord row, Dictionary<string, Account> people)
    {
        Review pr = row.Value;
        IReadOnlyList<ReviewAction> Actions(string? findingId) =>
            User.Role == Role.Manager ? [] : ReviewWorkflow.Available(pr, User.Actor, findingId);

        return new
        {
            pr.Id, pr.ProjectId, pr.AuthorId, AuthorName = people[pr.AuthorId].Name, pr.Title, pr.Branch,
            pr.Target, pr.Sha, pr.Updated, pr.ExternalId, pr.Url, pr.State, pr.CiState, pr.AiState, pr.HasRequest,
            row.Version, Actions = Actions(null),
            Checks = pr.Checks.Select(check => new
            {
                check.Id, Source = check.Source.ToString(), check.Level, check.Rule,
                check.Title, check.Detail, check.File, check.Line, check.Suggestion,
                check.Resolution, check.Reason, check.Decision, Actions = Actions(check.Id)
            }),
            History = pr.History.Select(item => new
            {
                item.At, item.Actor, item.Kind, item.Text, item.Action,
                ActorName = people.GetValueOrDefault(item.Actor)?.Name ?? "ReviewHub"
            })
        };
    }
}
