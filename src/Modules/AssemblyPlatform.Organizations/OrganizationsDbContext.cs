using AssemblyPlatform.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AssemblyPlatform.Organizations;

internal sealed class OrganizationsDbContext(DbContextOptions<OrganizationsDbContext> options)
    : ModuleDbContext(options, Schema)
{
    public const string Schema = "organizations";

    public DbSet<Organization> Organizations => Set<Organization>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var organization = modelBuilder.Entity<Organization>();
        organization.Property(o => o.Name).HasMaxLength(Organization.MaximumNameLength);
        organization.Property(o => o.CreatedAt).HasDefaultValueSql("now()");
    }
}

internal sealed class OrganizationsDbContextFactory : IDesignTimeDbContextFactory<OrganizationsDbContext>
{
    public OrganizationsDbContext CreateDbContext(string[] args) =>
        new(ModuleDatabase.DesignTimeOptions<OrganizationsDbContext>(OrganizationsDbContext.Schema));
}
