using AssemblyPlatform.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AssemblyPlatform.Work;

internal sealed class WorkDbContext(DbContextOptions<WorkDbContext> options) : ModuleDbContext(options, Schema)
{
    public const string Schema = "work";

    /// <summary>Dollars, down to the hundredth of a cent, because one agent call can cost less than a cent.</summary>
    private const int MoneyPrecision = 12;
    private const int MoneyScale = 4;

    public DbSet<Outcome> Outcomes => Set<Outcome>();
    public DbSet<OrganizationSettings> Settings => Set<OrganizationSettings>();
    public DbSet<Decision> Decisions => Set<Decision>();
    public DbSet<OutcomeTask> Tasks => Set<OutcomeTask>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<Finding> Findings => Set<Finding>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<HistoryEntry> History => Set<HistoryEntry>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<RecordedRequest> Requests => Set<RecordedRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        MapOutcomes(modelBuilder);
        MapTasks(modelBuilder);
        MapReviews(modelBuilder);
        MapConversation(modelBuilder);

        // No foreign key to the outcome: an agent may ask about one that does not exist, and that is kept too.
        var request = modelBuilder.Entity<RecordedRequest>().ToTable("agent_requests");
        request.Property(r => r.Action).HasConversion<string>().HasMaxLength(50);
        // Not now(), which is when the transaction began: a request that waited its turn would sort too early.
        request.Property(r => r.AnsweredAt).HasDefaultValueSql("clock_timestamp()");
        request.HasIndex(r => new { r.OrganizationId, r.OutcomeId, r.AnsweredAt });
    }

    private static void MapOutcomes(ModelBuilder modelBuilder)
    {
        var outcome = modelBuilder.Entity<Outcome>();
        outcome.Property(o => o.Statement).HasMaxLength(Outcome.MaximumStatementLength);
        outcome.Property(o => o.State).HasConversion<string>().HasMaxLength(50);
        outcome.Property(o => o.StatedAt).HasDefaultValueSql("now()");
        outcome.Property<uint>("Version").IsRowVersion();
        outcome.Property(o => o.ResultCommit).HasMaxLength(Submission.CommitLength);
        outcome.ComplexProperty(o => o.Rules, MapRules);
        outcome.HasIndex(o => new { o.OrganizationId, o.StatedAt });

        outcome.ComplexProperty(o => o.Obstacle, obstacle =>
            obstacle.Property(o => o.Kind).HasConversion<string>().HasMaxLength(50));
        outcome.ComplexProperty(o => o.Wait, wait =>
            wait.Property(w => w.Reason).HasMaxLength(Wait.MaximumReasonLength));
        outcome.ComplexProperty(o => o.Delivery, delivery =>
        {
            delivery.Property(d => d.Branch).HasMaxLength(100);
            delivery.Property(d => d.Commit).HasMaxLength(Submission.CommitLength);
            delivery.Property(d => d.State).HasConversion<string>().HasMaxLength(50);
            delivery.Property(d => d.Problem).HasMaxLength(Deliveries.MaximumProblemLength);
            delivery.Property(d => d.PullRequestUrl).HasMaxLength(500);
        });
        outcome.Property(o => o.PlanningCap).HasPrecision(MoneyPrecision, MoneyScale);

        var settings = modelBuilder.Entity<OrganizationSettings>();
        settings.HasKey(s => s.OrganizationId);
        settings.ComplexProperty(s => s.Rules, MapRules);

        var decision = modelBuilder.Entity<Decision>();
        decision.Property(d => d.Kind).HasConversion<string>().HasMaxLength(50);
        decision.Property(d => d.Words).HasMaxLength(Decision.MaximumWordsLength);
        decision.Property(d => d.Cap).HasPrecision(MoneyPrecision, MoneyScale);
        decision.Property(d => d.Commit).HasMaxLength(Submission.CommitLength);
        decision.Property(d => d.DecidedAt).HasDefaultValueSql("clock_timestamp()");
        decision.HasOne<Outcome>().WithMany().HasForeignKey(d => d.OutcomeId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void MapTasks(ModelBuilder modelBuilder)
    {
        var task = modelBuilder.Entity<OutcomeTask>();
        task.Property(t => t.Title).HasMaxLength(OutcomeTask.MaximumTitleLength);
        task.Property(t => t.Check).HasMaxLength(OutcomeTask.MaximumCheckLength);
        task.Property(t => t.Cap).HasPrecision(MoneyPrecision, MoneyScale);
        task.HasOne<Outcome>().WithMany().HasForeignKey(t => t.OutcomeId).OnDelete(DeleteBehavior.Restrict);
        task.HasIndex(t => new { t.OutcomeId, t.Position }).IsUnique();

        var assignment = modelBuilder.Entity<Assignment>();
        assignment.Property(a => a.State).HasConversion<string>().HasMaxLength(50);
        assignment.Property(a => a.OfferedAt).HasDefaultValueSql("clock_timestamp()");
        assignment.HasOne<OutcomeTask>().WithMany().HasForeignKey(a => a.TaskId).OnDelete(DeleteBehavior.Restrict);

        // The database itself refuses a second agent on the same task.
        assignment.HasIndex(a => a.TaskId).IsUnique().HasFilter("state <> 'Withdrawn'");

        // No foreign key to the task: a later plan may drop one that an agent worked on.
        var session = modelBuilder.Entity<Session>();
        session.Property(s => s.Purpose).HasConversion<string>().HasMaxLength(50);
        session.Property(s => s.State).HasConversion<string>().HasMaxLength(50);
        session.Property(s => s.Spent).HasPrecision(MoneyPrecision, MoneyScale);
        session.Property(s => s.Problem).HasMaxLength(Session.MaximumProblemLength);
        session.Property(s => s.StartedAt).HasDefaultValueSql("clock_timestamp()");
        session.HasOne<Outcome>().WithMany().HasForeignKey(s => s.OutcomeId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void MapReviews(ModelBuilder modelBuilder)
    {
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
    }

    private static void MapConversation(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Note>().Property(n => n.Text).HasMaxLength(Note.MaximumTextLength);

        var question = modelBuilder.Entity<Question>();
        question.Property(q => q.Text).HasMaxLength(Question.MaximumTextLength);
        question.Property(q => q.Answer).HasMaxLength(Question.MaximumTextLength);
        question.Property(q => q.AskedAt).HasDefaultValueSql("clock_timestamp()");
        question.HasOne<Outcome>().WithMany().HasForeignKey(q => q.OutcomeId).OnDelete(DeleteBehavior.Restrict);

        var entry = modelBuilder.Entity<HistoryEntry>().ToTable("history");
        entry.Property(e => e.Kind).HasConversion<string>().HasMaxLength(50);
        entry.Property(e => e.Refused).HasConversion<string>().HasMaxLength(50);
        entry.Property(e => e.HappenedAt).HasDefaultValueSql("clock_timestamp()");
        entry.HasOne<Outcome>().WithMany().HasForeignKey(e => e.OutcomeId).OnDelete(DeleteBehavior.Restrict);
        entry.HasIndex(e => new { e.ProjectId, e.Id });
    }

    private static void MapRules(ComplexPropertyBuilder<OutcomeRules> rules)
    {
        rules.Property(r => r.StartOfWork).HasConversion<string>().HasMaxLength(50);
        rules.Property(r => r.StuckAgent).HasConversion<string>().HasMaxLength(50);
        rules.Property(r => r.Merging).HasConversion<string>().HasMaxLength(50);
        rules.Property(r => r.SpendingCap).HasPrecision(MoneyPrecision, MoneyScale);
        rules.Property(r => r.LeadMayRaiseCapTo).HasPrecision(MoneyPrecision, MoneyScale);
    }
}

internal sealed class WorkDbContextFactory : IDesignTimeDbContextFactory<WorkDbContext>
{
    public WorkDbContext CreateDbContext(string[] args) =>
        new(ModuleDatabase.DesignTimeOptions<WorkDbContext>(WorkDbContext.Schema));
}
