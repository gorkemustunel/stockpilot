using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class ReturnItemConfiguration : IEntityTypeConfiguration<ReturnItem>
{
    public void Configure(EntityTypeBuilder<ReturnItem> builder)
    {
        builder.HasIndex(x => x.ReturnHeaderId);
        builder.HasIndex(x => x.OrderItemId);
        builder.HasIndex(x => x.ProductId);

        builder.HasIndex(x => new { x.ReturnHeaderId, x.OrderItemId })
            .IsUnique();

        builder.ToTable(x => x.HasCheckConstraint("CK_ReturnItems_Quantity_Positive", "[Quantity] > 0"));

        builder.HasOne(x => x.ReturnHeader)
            .WithMany(x => x.Items)
            .HasForeignKey(x => x.ReturnHeaderId);

        builder.HasOne(x => x.OrderItem)
            .WithMany(x => x.ReturnItems)
            .HasForeignKey(x => x.OrderItemId);

        builder.HasOne(x => x.Product)
            .WithMany(x => x.ReturnItems)
            .HasForeignKey(x => x.ProductId);
    }
}
