using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.Property(x => x.CompanyName).IsRequired().HasMaxLength(150);
        builder.Property(x => x.ContactName).HasMaxLength(100);
        builder.Property(x => x.Phone).HasMaxLength(30);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.TaxNumber).HasMaxLength(50);
        builder.Property(x => x.Address).HasMaxLength(500);

        builder.HasIndex(x => x.CompanyName);
    }
}
