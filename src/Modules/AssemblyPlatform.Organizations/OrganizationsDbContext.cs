using AssemblyPlatform.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AssemblyPlatform.Organizations;

internal sealed class OrganizationsDbContext(DbContextOptions<OrganizationsDbContext> options)
    : ModuleDbContext(options, Schema)
{
    public const string Schema = "organizations";

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Repository> Repositories => Set<Repository>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Agent> Agents => Set<Agent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var organization = modelBuilder.Entity<Organization>();
        organization.Property(o => o.Name).HasMaxLength(Organization.MaximumNameLength);
        organization.Property(o => o.CreatedAt).HasDefaultValueSql("now()");

        var team = modelBuilder.Entity<Team>();
        team.Property(t => t.Name).HasMaxLength(Team.MaximumNameLength);
        team.HasOne<Organization>().WithMany().HasForeignKey(t => t.OrganizationId).OnDelete(DeleteBehavior.Restrict);

        team.HasOne<Agent>().WithMany().HasForeignKey(t => t.LeadId).OnDelete(DeleteBehavior.Restrict);

        // Keys to a team or role include the organization, so the database itself refuses one from elsewhere.
        var project = modelBuilder.Entity<Project>();
        project.Property(p => p.Name).HasMaxLength(Project.MaximumNameLength);
        project.HasOne<Team>().WithMany()
            .HasForeignKey(p => new { p.OrganizationId, p.TeamId })
            .HasPrincipalKey(t => new { t.OrganizationId, t.Id })
            .OnDelete(DeleteBehavior.Restrict);

        var repository = modelBuilder.Entity<Repository>();
        repository.Property(r => r.Url).HasMaxLength(Repository.MaximumUrlLength);
        repository.HasOne<Project>().WithMany()
            .HasForeignKey(r => new { r.OrganizationId, r.ProjectId })
            .HasPrincipalKey(p => new { p.OrganizationId, p.Id })
            .OnDelete(DeleteBehavior.Restrict);

        var role = modelBuilder.Entity<Role>();
        role.Property(r => r.Name).HasMaxLength(Role.MaximumNameLength);
        role.Property(r => r.Instructions).HasMaxLength(Role.MaximumInstructionsLength);
        role.HasOne<Team>().WithMany()
            .HasForeignKey(r => new { r.OrganizationId, r.TeamId })
            .HasPrincipalKey(t => new { t.OrganizationId, t.Id })
            .OnDelete(DeleteBehavior.Restrict);

        var agent = modelBuilder.Entity<Agent>();
        agent.Property(a => a.Name).HasMaxLength(Agent.MaximumNameLength);
        agent.Property(a => a.Program).HasMaxLength(Agent.MaximumNameLength);
        agent.HasOne<Role>().WithMany()
            .HasForeignKey(a => new { a.OrganizationId, a.RoleId })
            .HasPrincipalKey(r => new { r.OrganizationId, r.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OrganizationsDbContextFactory : IDesignTimeDbContextFactory<OrganizationsDbContext>
{
    public OrganizationsDbContext CreateDbContext(string[] args) =>
        new(ModuleDatabase.DesignTimeOptions<OrganizationsDbContext>(OrganizationsDbContext.Schema));
}
