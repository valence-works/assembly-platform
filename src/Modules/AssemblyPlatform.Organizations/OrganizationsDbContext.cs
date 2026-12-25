using AssemblyPlatform.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AssemblyPlatform.Organizations;

internal sealed class OrganizationsDbContext(DbContextOptions<OrganizationsDbContext> options)
    : ModuleDbContext(options, Schema)
{
    public const string Schema = "organizations";

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Agent> Agents => Set<Agent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var organization = modelBuilder.Entity<Organization>();
        organization.Property(o => o.Name).HasMaxLength(Organization.MaximumNameLength);
        organization.Property(o => o.CreatedAt).HasDefaultValueSql("now()");

        var role = modelBuilder.Entity<Role>();
        role.Property(r => r.Name).HasMaxLength(Role.MaximumNameLength);
        role.Property(r => r.Instructions).HasMaxLength(Role.MaximumInstructionsLength);
        role.HasOne<Organization>().WithMany().HasForeignKey(r => r.OrganizationId).OnDelete(DeleteBehavior.Restrict);

        // The key includes the organization, so the database itself refuses a role from another one.
        var agent = modelBuilder.Entity<Agent>();
        agent.Property(a => a.Name).HasMaxLength(Agent.MaximumNameLength);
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
