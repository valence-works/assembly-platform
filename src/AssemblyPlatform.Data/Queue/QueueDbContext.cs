using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AssemblyPlatform.Data.Queue;

public sealed class QueueDbContext(DbContextOptions<QueueDbContext> options) : ModuleDbContext(options, Schema)
{
    public const string Schema = "queue";

    public DbSet<QueueItem> Items => Set<QueueItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var item = modelBuilder.Entity<QueueItem>();
        item.Property(i => i.Kind).HasMaxLength(100);
        item.Property(i => i.AvailableAt).HasDefaultValueSql("now()");
        item.HasIndex(i => new { i.Kind, i.SubjectId }).IsUnique();
        item.HasIndex(i => i.AvailableAt);
    }
}

internal sealed class QueueDbContextFactory : IDesignTimeDbContextFactory<QueueDbContext>
{
    public QueueDbContext CreateDbContext(string[] args) =>
        new(ModuleDatabase.DesignTimeOptions<QueueDbContext>(QueueDbContext.Schema));
}
