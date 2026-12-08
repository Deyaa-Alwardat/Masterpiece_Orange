using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("messages", table =>
        {
        });
        entity.HasKey(x => x.Id).HasName("PK_messages");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.ThreadId).HasColumnName("thread_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.SenderId).HasColumnName("sender_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Body).HasColumnName("body").HasColumnType("nvarchar(2000)").HasMaxLength(2000).IsRequired();
        entity.Property(x => x.SentAt).HasColumnName("sent_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(x => x.ClientRequestId).HasColumnName("client_request_id");
        entity.HasIndex(x => new { x.SenderId, x.ClientRequestId }).IsUnique()
            .HasFilter("[client_request_id] IS NOT NULL").HasDatabaseName("UX_messages_sender_request");
        entity.HasIndex(x => new { x.ThreadId, x.Id }).HasDatabaseName("IX_messages_thread_id_id");
        entity.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ThreadId).HasConstraintName("FK_messages_thread_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.SenderId).HasConstraintName("FK_messages_sender_id").OnDelete(DeleteBehavior.NoAction);
    }
}
