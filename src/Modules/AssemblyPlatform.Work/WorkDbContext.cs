using AssemblyPlatform.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AssemblyPlatform.Work;

internal sealed class WorkDbContext(DbContextOptions<WorkDbContext> options) : ModuleDbContext(options, Schema)
{
    public const string Schema = "work";

    public DbSet<Outcome> Outcomes => Set<Outcome>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var outcome = modelBuilder.Entity<Outcome>();
        outcome.Property(o => o.Statement).HasMaxLength(Outcome.MaximumStatementLength);
        outcome.Property(o => o.State).HasConversion<string>().HasMaxLength(50);
        outcome.Property(o => o.StatedAt).HasDefaultValueSql("now()");
        outcome.Property<uint>("Version").IsRowVersion();
        outcome.HasIndex(o => new { o.OrganizationId, o.StatedAt });
    }
}

internal sealed class WorkDbContextFactory : IDesignTimeDbContextFactory<WorkDbContext>
{
    public WorkDbContext CreateDbContext(string[] args) =>
        new(ModuleDatabase.DesignTimeOptions<WorkDbContext>(WorkDbContext.Schema));
}
