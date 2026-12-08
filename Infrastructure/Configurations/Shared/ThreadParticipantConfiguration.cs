using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class ThreadParticipantConfiguration : IEntityTypeConfiguration<ThreadParticipant>
{
    public void Configure(EntityTypeBuilder<ThreadParticipant> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("thread_participants", table =>
        {
        });
        entity.HasKey(x => new { x.ThreadId, x.UserId }).HasName("PK_thread_participants");
        entity.Property(x => x.ThreadId).HasColumnName("thread_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.LastReadAt).HasColumnName("last_read_at").HasColumnType("datetime2");
        entity.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ThreadId).HasConstraintName("FK_thread_participants_thread_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_thread_participants_user_id").OnDelete(DeleteBehavior.NoAction);
    }
}
