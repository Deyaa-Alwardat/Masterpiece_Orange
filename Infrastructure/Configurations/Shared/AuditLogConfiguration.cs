using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("audit_log", table =>
        {
        });
        entity.HasKey(x => x.Id).HasName("PK_audit_log");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.ActorId).HasColumnName("actor_id").HasColumnType("int");
        entity.Property(x => x.Action).HasColumnName("action").HasColumnType("nvarchar(80)").HasMaxLength(80).IsRequired();
        entity.Property(x => x.Detail).HasColumnName("detail").HasColumnType("nvarchar(300)").HasMaxLength(300);
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).HasConstraintName("FK_audit_log_actor_id").OnDelete(DeleteBehavior.NoAction);
    }
}
