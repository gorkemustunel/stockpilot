using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class ApprovalHistoryConfiguration : IEntityTypeConfiguration<ApprovalHistory>
{
    public void Configure(EntityTypeBuilder<ApprovalHistory> builder)
    {
        builder.Property(x => x.Decision).IsRequired().HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.FromStepKey).IsRequired().HasMaxLength(100);
        builder.Property(x => x.ToStepKey).HasMaxLength(100);
        builder.Property(x => x.UserName).IsRequired().HasMaxLength(150);
        builder.Property(x => x.Role).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.Property(x => x.IpAddress).HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasMaxLength(500);

        builder.HasIndex(x => new { x.WorkflowInstanceId, x.DecisionDateUtc });
        builder.HasIndex(x => new { x.Decision, x.DecisionDateUtc });
        builder.HasIndex(x => new { x.UserId, x.DecisionDateUtc });
    }
}
