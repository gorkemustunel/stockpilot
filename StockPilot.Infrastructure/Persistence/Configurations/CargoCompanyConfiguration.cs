using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class CargoCompanyConfiguration : IEntityTypeConfiguration<CargoCompany>
{
    public void Configure(EntityTypeBuilder<CargoCompany> builder)
    {
        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.TrackingUrl).HasMaxLength(500);
    }
}
