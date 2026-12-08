using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("notifications", table =>
        {
            table.HasCheckConstraint("CK_notifications_type", "type IN ('request', 'approved', 'declined', 'paid', 'cancelled', 'expired')");
        });
        entity.HasKey(x => x.Id).HasName("PK_notifications");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.BookingId).HasColumnName("booking_id").HasColumnType("int");
        entity.Property(x => x.ConsultationId).HasColumnName("consultation_id").HasColumnType("int");
        entity.Property(x => x.Type).HasColumnName("type").HasColumnType("nvarchar(15)").HasMaxLength(15).IsRequired();
        entity.Property(x => x.Title).HasColumnName("title").HasColumnType("nvarchar(120)").HasMaxLength(120).IsRequired();
        entity.Property(x => x.Body).HasColumnName("body").HasColumnType("nvarchar(400)").HasMaxLength(400).IsRequired();
        entity.Property(x => x.Href).HasColumnName("href").HasColumnType("varchar(200)").HasMaxLength(200).IsUnicode(false);
        entity.Property(x => x.IsRead).HasColumnName("is_read").HasColumnType("bit").IsRequired().HasDefaultValue(false);
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_notifications_user_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).HasConstraintName("FK_notifications_booking_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Consultation>().WithMany().HasForeignKey(x => x.ConsultationId).HasConstraintName("FK_notifications_consultation_id").OnDelete(DeleteBehavior.NoAction);
    }
}
