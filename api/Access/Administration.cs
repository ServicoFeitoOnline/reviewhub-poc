using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ReviewHub.Data;
using ReviewHub.Domain;

namespace ReviewHub.Access;

public sealed record AccountEdit(string Name, string Email, [property: JsonRequired] Role Role, bool Active, bool AllProjects,
    string[] ProjectIds, string? Password, string? GitLab, string? Bitbucket, Guid? Stamp);
public sealed record ProjectEdit(string Id, string Name, string Platform, string Repository,
    string Pipeline, string Tech, string LeadEmail, Guid? Version);
public sealed record RuleEdit(Guid Version, bool Enabled, string Description);

public sealed class Administration(ReviewDb db, Session session, IPasswordHasher<Account> hasher)
{
    public async Task<IResult> SaveAccount(string? id, AccountEdit input, CancellationToken token)
    {
        session.RequireOwner();
        if (id == session.Current.Id) throw new DomainException("Outro administrador deve alterar o seu acesso.");
        if (!Enum.IsDefined(input.Role)) throw new DomainException("Escolha um perfil válido.");

        string email = Validation.Email(input.Email);
        string name = Validation.Required(input.Name, "o nome");
        string? gitLab = Validation.Optional(input.GitLab)?.ToLowerInvariant();
        string? bitbucket = Validation.Optional(input.Bitbucket);
        if (bitbucket is not null)
        {
            if (!Guid.TryParse(bitbucket, out Guid uuid)) throw new DomainException("UUID do Bitbucket inválido.");
            bitbucket = uuid.ToString("B");
        }
        bool duplicate = await db.Accounts.AnyAsync(a => a.Id != id &&
            (a.Email == email || (gitLab != null && a.GitLab == gitLab) ||
             (bitbucket != null && a.Bitbucket == bitbucket)), token);
        if (duplicate) throw new DomainException("E-mail ou identidade externa já vinculada a outra conta.");

        List<string> projects = input.AllProjects ? [] : (input.ProjectIds ?? []).Distinct().ToList();
        if (!input.AllProjects && (projects.Count == 0 ||
            await db.Projects.CountAsync(p => projects.Contains(p.Id), token) != projects.Count))
            throw new DomainException("Escolha ao menos um projeto válido.");

        Account account;
        if (id is null)
        {
            account = new Account { Id = Guid.NewGuid().ToString("N"), Email = email, Name = name };
            db.Accounts.Add(account);
        }
        else
        {
            account = await db.Accounts.FindAsync([id], token) ?? throw new DomainException("Conta não encontrada.");
            if (input.Stamp != account.Stamp) throw new StaleDataException();
            if (account.PasswordHash is null && !string.IsNullOrEmpty(input.Password))
                throw new DomainException("Esta conta usa acesso local.");
        }
        if (id is null || !string.IsNullOrEmpty(input.Password))
            account.PasswordHash = hasher.HashPassword(account, Validation.Password(input.Password));

        account.Name = name;
        account.Email = email;
        account.GitLab = gitLab;
        account.Bitbucket = bitbucket;
        account.Role = input.Role;
        account.Active = input.Active;
        account.AllProjects = input.AllProjects;
        account.ProjectIds = projects;
        account.Stamp = Guid.NewGuid();
        await db.SaveChangesAsync(token);
        return Results.NoContent();
    }

    public async Task<IResult> SaveProject(ProjectEdit input, CancellationToken token)
    {
        session.RequireOwner();
        string id = Validation.Required(input.Id, "o identificador");
        string repository = Validation.Required(input.Repository, "o repositório");
        if (!Validation.Slug().IsMatch(id)) throw new DomainException("Use letras minúsculas, números e hífens no identificador.");
        if (input.Platform is not ("GitLab" or "Bitbucket") || !Validation.Repository().IsMatch(repository) ||
            (input.Platform == "Bitbucket" && repository.Count(c => c == '/') != 1))
            throw new DomainException("Informe a plataforma e o caminho do repositório, como equipe/projeto.");

        Project? project = await db.Projects.FindAsync([id], token);
        string name = Validation.Required(input.Name, "o nome");
        string tech = Validation.Required(input.Tech, "a tecnologia");
        string pipeline = Validation.Required(input.Pipeline, "a pipeline");
        string email = Validation.Email(input.LeadEmail);
        if (project is null)
        {
            if (input.Version is not null) throw new StaleDataException();
            if (await db.Projects.AnyAsync(p => p.Platform == input.Platform && p.Repository == repository, token))
                throw new DomainException("Já existe um projeto para esse repositório.");
            db.Projects.Add(new Project
            {
                Id = id, Name = name, Tech = tech, Pipeline = pipeline, Platform = input.Platform,
                Repository = repository, LeadEmail = email, Rules = RuleCatalog.ForProject(id)
            });
        }
        else
        {
            if (input.Version is null) throw new DomainException("Este identificador já está em uso.");
            if (input.Version != project.Version) throw new StaleDataException();
            if (project.Platform != input.Platform || project.Repository != repository)
                throw new DomainException("Cadastre um novo projeto para usar outro repositório.");
            project.Name = name;
            project.LeadEmail = email;
            project.Pipeline = pipeline;
            project.Tech = tech;
            project.Version = Guid.NewGuid();
        }
        await db.SaveChangesAsync(token);
        return Results.NoContent();
    }

    public async Task<IResult> SaveRule(string id, string code, RuleEdit input, CancellationToken token)
    {
        if (!session.Current.CanManage(id)) throw new ForbiddenException();
        Project? project = await db.Projects.Include(p => p.Rules).SingleOrDefaultAsync(p => p.Id == id, token);
        ProjectRule? rule = project?.Rules.FirstOrDefault(r => r.Code == code);
        if (project is null || rule is null) return Results.NotFound();
        if (input.Version != project.Version) throw new StaleDataException();
        if (!input.Enabled && code is RuleIds.Build or RuleIds.Test)
            throw new DomainException("Compilação e testes são verificações obrigatórias.");
        if (rule.Definition.Source == CheckSource.IA)
            rule.Description = Validation.Required(input.Description, "a instrução", Validation.RuleLimit);
        rule.Enabled = input.Enabled;
        if (!project.Rules.Any(r => r.Enabled && r.Definition.Source == CheckSource.IA))
            throw new DomainException("Mantenha ao menos uma regra de IA ativa.");
        project.Version = Guid.NewGuid();
        await db.SaveChangesAsync(token);
        return Results.NoContent();
    }
}
