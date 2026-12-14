using AgentDesk.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgentDesk.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<TaskProposal> Proposals => Set<TaskProposal>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TaskItem>(task =>
        {
            task.ToTable("Tasks");
            task.HasKey(t => t.Id);

            task.Property(t => t.Title).HasMaxLength(TaskItem.TitleMaxLength).IsRequired();
            task.Property(t => t.Description).HasMaxLength(TaskItem.DescriptionMaxLength);

            // Store enums as readable text ("InProgress") instead of magic numbers.
            task.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
            task.Property(t => t.Priority).HasConversion<string>().HasMaxLength(20);

            task.HasIndex(t => t.Status);
            task.HasIndex(t => t.DueDate);
        });

        modelBuilder.Entity<TaskProposal>(proposal =>
        {
            proposal.ToTable("TaskProposals");
            proposal.HasKey(p => p.Id);

            proposal.Property(p => p.Action).HasConversion<string>().HasMaxLength(20);
            proposal.Property(p => p.State).HasConversion<string>().HasMaxLength(20);
            proposal.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            proposal.Property(p => p.Priority).HasConversion<string>().HasMaxLength(20);
            proposal.Property(p => p.Title).HasMaxLength(TaskItem.TitleMaxLength);
            proposal.Property(p => p.Description).HasMaxLength(TaskItem.DescriptionMaxLength);
            proposal.Property(p => p.Reason).HasMaxLength(TaskProposal.ReasonMaxLength);
            proposal.Property(p => p.Source).HasMaxLength(20);

            proposal.HasIndex(p => p.State);
        });

        modelBuilder.Entity<AuditLogEntry>(entry =>
        {
            entry.ToTable("AuditLog");
            entry.HasKey(e => e.Id);

            entry.Property(e => e.TaskTitle).HasMaxLength(TaskItem.TitleMaxLength).IsRequired();
            entry.Property(e => e.Action).HasConversion<string>().HasMaxLength(20);
            entry.Property(e => e.Source).HasConversion<string>().HasMaxLength(20);
            entry.Property(e => e.Changes).IsRequired();

            entry.HasIndex(e => e.TaskId);
            entry.HasIndex(e => e.TimestampUtc);
        });
    }
}
