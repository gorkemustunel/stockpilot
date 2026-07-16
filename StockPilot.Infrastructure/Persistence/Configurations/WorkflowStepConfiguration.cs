using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class WorkflowStepConfiguration : IEntityTypeConfiguration<WorkflowStep>
{
    public void Configure(EntityTypeBuilder<WorkflowStep> builder)
    {
        builder.Property(x => x.StepKey).IsRequired().HasMaxLength(100);
        builder.Property(x => x.DisplayName).IsRequired().HasMaxLength(150);
        builder.Property(x => x.RequiredRole).HasMaxLength(100);

        builder.HasIndex(x => new { x.WorkflowDefinitionId, x.StepKey }).IsUnique();
        builder.HasIndex(x => new { x.WorkflowDefinitionId, x.Sequence });
        builder.HasMany(x => x.Actions)
            .WithOne(x => x.WorkflowStep)
            .HasForeignKey(x => x.WorkflowStepId);
    }
}
