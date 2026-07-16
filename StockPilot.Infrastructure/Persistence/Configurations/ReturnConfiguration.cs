using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class ReturnConfiguration : IEntityTypeConfiguration<Return>
{
    public void Configure(EntityTypeBuilder<Return> builder)
    {
        builder.ToTable("LegacyReturns");

        builder.Property(x => x.Description).HasMaxLength(500);

        builder.HasOne(x => x.Order)
            .WithMany(x => x.Returns)
            .HasForeignKey(x => x.OrderId);

        builder.HasOne(x => x.Product)
            .WithMany(x => x.Returns)
            .HasForeignKey(x => x.ProductId);

        builder.HasOne(x => x.ReturnReason)
            .WithMany(x => x.Returns)
            .HasForeignKey(x => x.ReturnReasonId);
    }
}
