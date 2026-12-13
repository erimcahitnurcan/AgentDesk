using AgentDesk.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgentDesk.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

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
    }
}
