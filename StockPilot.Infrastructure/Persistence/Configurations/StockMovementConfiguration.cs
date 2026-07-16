using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.Property(x => x.PreviousQuantity);
        builder.Property(x => x.NewQuantity);
        builder.Property(x => x.SignedQuantity);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.ReferenceNo).HasMaxLength(100);
        builder.Property(x => x.ReceiptDedupKey).HasMaxLength(200);

        builder.HasIndex(x => x.ReceiptDedupKey)
            .IsUnique()
            .HasFilter("[ReceiptDedupKey] IS NOT NULL");

        builder.HasOne(x => x.Product)
            .WithMany(x => x.StockMovements)
            .HasForeignKey(x => x.ProductId);

        builder.HasOne(x => x.Warehouse)
            .WithMany(x => x.StockMovements)
            .HasForeignKey(x => x.WarehouseId);

        builder.HasOne(x => x.Shelf)
            .WithMany(x => x.StockMovements)
            .HasForeignKey(x => x.ShelfId);
    }
}
