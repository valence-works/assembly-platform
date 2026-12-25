using AssemblyPlatform.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AssemblyPlatform.Work;

internal sealed class WorkDbContext(DbContextOptions<WorkDbContext> options) : ModuleDbContext(options, Schema)
{
    public const string Schema = "work";

    public DbSet<Outcome> Outcomes => Set<Outcome>();
    public DbSet<OutcomeTask> Tasks => Set<OutcomeTask>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<Finding> Findings => Set<Finding>();
    public DbSet<RecordedRequest> Requests => Set<RecordedRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var outcome = modelBuilder.Entity<Outcome>();
        outcome.Property(o => o.Statement).HasMaxLength(Outcome.MaximumStatementLength);
        outcome.Property(o => o.State).HasConversion<string>().HasMaxLength(50);
        outcome.Property(o => o.StatedAt).HasDefaultValueSql("now()");
        outcome.Property<uint>("Version").IsRowVersion();
        outcome.HasIndex(o => new { o.OrganizationId, o.StatedAt });

        var task = modelBuilder.Entity<OutcomeTask>();
        task.Property(t => t.Title).HasMaxLength(OutcomeTask.MaximumTitleLength);
        task.Property(t => t.Check).HasMaxLength(OutcomeTask.MaximumCheckLength);
        task.HasOne<Outcome>().WithMany().HasForeignKey(t => t.OutcomeId).OnDelete(DeleteBehavior.Restrict);
        task.HasIndex(t => new { t.OutcomeId, t.Position }).IsUnique();

        var assignment = modelBuilder.Entity<Assignment>();
        assignment.Property(a => a.State).HasConversion<string>().HasMaxLength(50);
        assignment.Property(a => a.OfferedAt).HasDefaultValueSql("clock_timestamp()");
        assignment.HasOne<OutcomeTask>().WithMany().HasForeignKey(a => a.TaskId).OnDelete(DeleteBehavior.Restrict);

        // The database itself refuses a second agent on the same task.
        assignment.HasIndex(a => a.TaskId).IsUnique().HasFilter("state <> 'Withdrawn'");

        var submission = modelBuilder.Entity<Submission>();
        submission.Property(s => s.Commit).HasMaxLength(Submission.CommitLength);
        submission.Property(s => s.Summary).HasMaxLength(Submission.MaximumSummaryLength);
        submission.Property(s => s.Approval).HasMaxLength(Submission.MaximumApprovalLength);
        submission.Property(s => s.State).HasConversion<string>().HasMaxLength(50);
        submission.Property(s => s.SubmittedAt).HasDefaultValueSql("clock_timestamp()");
        submission.HasOne<OutcomeTask>().WithMany().HasForeignKey(s => s.TaskId).OnDelete(DeleteBehavior.Restrict);
        submission.HasIndex(s => new { s.TaskId, s.Number }).IsUnique();
        submission.HasIndex(s => new { s.TaskId, s.Commit }).IsUnique();

        var finding = modelBuilder.Entity<Finding>();
        finding.Property(f => f.Text).HasMaxLength(Finding.MaximumTextLength);
        finding.Property(f => f.ReportedAt).HasDefaultValueSql("clock_timestamp()");
        finding.HasOne<Submission>().WithMany().HasForeignKey(f => f.SubmissionId).OnDelete(DeleteBehavior.Restrict);

        // No foreign key to the outcome: an agent may ask about one that does not exist, and that is kept too.
        var request = modelBuilder.Entity<RecordedRequest>().ToTable("agent_requests");
        request.Property(r => r.Action).HasConversion<string>().HasMaxLength(50);
        // Not now(), which is when the transaction began: a request that waited its turn would sort too early.
        request.Property(r => r.AnsweredAt).HasDefaultValueSql("clock_timestamp()");
        request.HasIndex(r => new { r.OrganizationId, r.OutcomeId, r.AnsweredAt });
    }
}

internal sealed class WorkDbContextFactory : IDesignTimeDbContextFactory<WorkDbContext>
{
    public WorkDbContext CreateDbContext(string[] args) =>
        new(ModuleDatabase.DesignTimeOptions<WorkDbContext>(WorkDbContext.Schema));
}
