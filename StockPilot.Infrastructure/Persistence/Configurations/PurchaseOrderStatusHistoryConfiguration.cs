using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class PurchaseOrderStatusHistoryConfiguration : IEntityTypeConfiguration<PurchaseOrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderStatusHistory> builder)
    {
        builder.Property(x => x.OldStatus)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.NewStatus)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.ChangedByUserName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Note)
            .HasMaxLength(500);

        builder.Property(x => x.ChangedDateUtc)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CorrelationId)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(x => x.EntityId);
        builder.HasIndex(x => x.ChangedDateUtc);
        builder.HasIndex(x => x.CorrelationId);
        builder.HasIndex(x => new { x.EntityId, x.ChangedDateUtc });
    }
}
