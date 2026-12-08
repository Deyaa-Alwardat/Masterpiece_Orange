using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("threads", table =>
        {
        });
        entity.HasKey(x => x.Id).HasName("PK_threads");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int");
        entity.Property(x => x.Subject).HasColumnName("subject").HasColumnType("nvarchar(150)").HasMaxLength(150).IsRequired();
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_threads_space_id").OnDelete(DeleteBehavior.NoAction);
    }
}
