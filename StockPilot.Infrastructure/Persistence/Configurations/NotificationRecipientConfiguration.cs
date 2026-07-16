using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockPilot.Domain.Entities;

namespace StockPilot.Infrastructure.Persistence.Configurations;

public class NotificationRecipientConfiguration : IEntityTypeConfiguration<NotificationRecipient>
{
    public void Configure(EntityTypeBuilder<NotificationRecipient> builder)
    {
        builder.Property(x => x.IsRead).IsRequired();
        builder.Property(x => x.IsArchived).IsRequired();

        builder.HasIndex(x => x.NotificationId);
        builder.HasIndex(x => x.ApplicationUserId);
        builder.HasIndex(x => new { x.ApplicationUserId, x.IsRead, x.IsArchived });
        builder.HasIndex(x => new { x.NotificationId, x.ApplicationUserId })
            .IsUnique();

        builder.HasOne(x => x.ApplicationUser)
            .WithMany()
            .HasForeignKey(x => x.ApplicationUserId);
    }
}
