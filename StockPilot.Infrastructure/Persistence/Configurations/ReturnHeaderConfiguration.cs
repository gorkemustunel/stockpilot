using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Identity;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class ReturnHeaderConfiguration : IEntityTypeConfiguration<ReturnHeader>
{
    public void Configure(EntityTypeBuilder<ReturnHeader> builder)
    {
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.ReturnNo)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.Description)
            .HasMaxLength(500);

        builder.HasIndex(x => x.ReturnNo)
            .IsUnique();

        builder.HasIndex(x => x.OrderId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedByUserId);

        builder.HasOne(x => x.Order)
            .WithMany(x => x.ReturnHeaders)
            .HasForeignKey(x => x.OrderId);

        builder.HasOne(x => x.ReturnReason)
            .WithMany(x => x.ReturnHeaders)
            .HasForeignKey(x => x.ReturnReasonId);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId);
    }
}
