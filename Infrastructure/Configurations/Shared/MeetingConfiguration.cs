using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class MeetingConfiguration : IEntityTypeConfiguration<Meeting>
{
    public void Configure(EntityTypeBuilder<Meeting> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("meetings", table =>
        {
            table.HasCheckConstraint("CK_meetings_duration_minutes_rule", "duration_minutes > 0");
            table.HasCheckConstraint("CK_meetings_status", "status IN ('scheduled', 'cancelled', 'done')");
        });
        entity.HasKey(x => x.Id).HasName("PK_meetings");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.CompanyId).HasColumnName("company_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.CreatedBy).HasColumnName("created_by").HasColumnType("int").IsRequired();
        entity.Property(x => x.Title).HasColumnName("title").HasColumnType("nvarchar(90)").HasMaxLength(90).IsRequired();
        entity.Property(x => x.MeetingDate).HasColumnName("meeting_date").HasColumnType("date").IsRequired();
        entity.Property(x => x.MeetingTime).HasColumnName("meeting_time").HasColumnType("time").IsRequired();
        entity.Property(x => x.DurationMinutes).HasColumnName("duration_minutes").HasColumnType("int").IsRequired().HasDefaultValue(30);
        entity.Property(x => x.Agenda).HasColumnName("agenda").HasColumnType("nvarchar(300)").HasMaxLength(300);
        entity.Property(x => x.RoomCode).HasColumnName("room_code").HasColumnType("varchar(50)").HasMaxLength(50).IsUnicode(false);
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("scheduled");
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).HasConstraintName("FK_meetings_company_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy).HasConstraintName("FK_meetings_created_by").OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(x => x.RoomCode).IsUnique().HasFilter("[room_code] IS NOT NULL").HasDatabaseName("UQ_meetings_room_code");
    }
}
