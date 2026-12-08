using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Users;

public sealed class BrowserPushDeviceConfiguration : IEntityTypeConfiguration<BrowserPushDevice>
{
    public void Configure(EntityTypeBuilder<BrowserPushDevice> e)
    {
        e.ToTable("browser_push_devices");
        e.HasKey(x => x.Id);
        e.Property(x => x.Id).HasColumnName("id");
        e.Property(x => x.UserId).HasColumnName("user_id");
        e.Property(x => x.EndpointHash).HasColumnName("endpoint_hash").HasMaxLength(64).IsUnicode(false);
        e.HasIndex(x => x.EndpointHash).IsUnique();
        e.Property(x => x.ProtectedSubscription).HasColumnName("protected_subscription").HasMaxLength(6000);
        e.Property(x => x.SecurityStamp).HasColumnName("security_stamp").HasMaxLength(64).IsUnicode(false);
        e.Property(x => x.Locale).HasColumnName("locale").HasMaxLength(2).IsUnicode(false);
        e.Property(x => x.Enabled).HasColumnName("enabled");
        e.Property(x => x.FirstNotificationId).HasColumnName("first_notification_id");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasIndex(x => new { x.UserId, x.Enabled });
        e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class BrowserPushDeliveryConfiguration : IEntityTypeConfiguration<BrowserPushDelivery>
{
    public void Configure(EntityTypeBuilder<BrowserPushDelivery> e)
    {
        e.ToTable("browser_push_deliveries");
        e.HasKey(x => new { x.DeviceId, x.NotificationId });
        e.Property(x => x.DeviceId).HasColumnName("device_id");
        e.Property(x => x.NotificationId).HasColumnName("notification_id");
        e.Property(x => x.Attempts).HasColumnName("attempts");
        e.Property(x => x.RetryAt).HasColumnName("retry_at");
        e.Property(x => x.CompletedAt).HasColumnName("completed_at");
        e.Property(x => x.StatusCode).HasColumnName("status_code");
        e.HasOne<BrowserPushDevice>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne<Notification>().WithMany().HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.NoAction);
    }
}
