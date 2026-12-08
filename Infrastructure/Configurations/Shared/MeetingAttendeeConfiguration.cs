using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class MeetingAttendeeConfiguration : IEntityTypeConfiguration<MeetingAttendee>
{
    public void Configure(EntityTypeBuilder<MeetingAttendee> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("meeting_attendees", table =>
        {
        });
        entity.HasKey(x => new { x.MeetingId, x.Email }).HasName("PK_meeting_attendees");
        entity.Property(x => x.MeetingId).HasColumnName("meeting_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Email).HasColumnName("email").HasColumnType("varchar(150)").HasMaxLength(150).IsUnicode(false).IsRequired();
        entity.HasOne<Meeting>().WithMany().HasForeignKey(x => x.MeetingId).HasConstraintName("FK_meeting_attendees_meeting_id").OnDelete(DeleteBehavior.Cascade);
    }
}
