using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class CompanySettingConfiguration : IEntityTypeConfiguration<CompanySetting>
{
    public void Configure(EntityTypeBuilder<CompanySetting> builder)
    {
        builder.ToTable("CompanySettings");

        builder.Property(x => x.CompanyName)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(x => x.TaxNumber)
            .HasMaxLength(50);

        builder.Property(x => x.TaxOffice)
            .HasMaxLength(100);

        builder.Property(x => x.Phone)
            .HasMaxLength(30);

        builder.Property(x => x.Email)
            .HasMaxLength(150);

        builder.Property(x => x.Address)
            .HasMaxLength(500);

        builder.Property(x => x.CurrencyCode)
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(x => x.DefaultVatRate)
            .HasPrecision(5, 2);

        builder.Property(x => x.RowVersion)
            .IsRowVersion();
    }
}
