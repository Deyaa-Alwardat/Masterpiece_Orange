using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Users;

public class UserPreferenceConfiguration : IEntityTypeConfiguration<UserPreference>
{
    public void Configure(EntityTypeBuilder<UserPreference> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("user_preferences", table =>
        {
        });
        entity.HasKey(x => x.UserId).HasName("PK_user_preferences");
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.EmailNotifications).HasColumnName("email_notifications").HasColumnType("bit").IsRequired().HasDefaultValue(true);
        entity.Property(x => x.PushNotifications).HasColumnName("push_notifications").HasColumnType("bit").IsRequired().HasDefaultValue(false);
        entity.Property(x => x.BookingAlerts).HasColumnName("booking_alerts").HasColumnType("bit").IsRequired().HasDefaultValue(true);
        entity.Property(x => x.MarketingEmails).HasColumnName("marketing_emails").HasColumnType("bit").IsRequired().HasDefaultValue(false);
        entity.Property(x => x.TimeZone).HasColumnName("time_zone").HasColumnType("varchar(40)").HasMaxLength(40).IsUnicode(false).IsRequired().HasDefaultValue("Asia/Amman");
        entity.Property(x => x.RowVersion).HasColumnName("row_version").IsRowVersion();
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_user_preferences_user_id").OnDelete(DeleteBehavior.Cascade);
    }
}
