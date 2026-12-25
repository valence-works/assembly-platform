using AssemblyPlatform.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AssemblyPlatform.Authority;

internal sealed class AuthorityDbContext(DbContextOptions<AuthorityDbContext> options)
    : ModuleDbContext(options, Schema)
{
    public const string Schema = "authority";

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var rolePermission = modelBuilder.Entity<RolePermission>();
        rolePermission.HasKey(p => new { p.RoleId, p.Permission });
        rolePermission.Property(p => p.Permission).HasConversion<string>().HasMaxLength(50);
    }
}

internal sealed class AuthorityDbContextFactory : IDesignTimeDbContextFactory<AuthorityDbContext>
{
    public AuthorityDbContext CreateDbContext(string[] args) =>
        new(ModuleDatabase.DesignTimeOptions<AuthorityDbContext>(AuthorityDbContext.Schema));
}
