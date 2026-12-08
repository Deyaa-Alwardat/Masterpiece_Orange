using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("support_tickets", table =>
        {
            table.HasCheckConstraint("CK_support_tickets_status", "status IN ('open', 'answered', 'closed')");
        });
        entity.HasKey(x => x.Id).HasName("PK_support_tickets");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Category).HasColumnName("category").HasColumnType("nvarchar(30)").HasMaxLength(30).IsRequired();
        entity.Property(x => x.Subject).HasColumnName("subject").HasColumnType("nvarchar(150)").HasMaxLength(150).IsRequired();
        entity.Property(x => x.Message).HasColumnName("message").HasColumnType("nvarchar(2000)").HasMaxLength(2000).IsRequired();
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("open");
        entity.Property(x => x.Reply).HasColumnName("reply").HasColumnType("nvarchar(2000)").HasMaxLength(2000);
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_support_tickets_user_id").OnDelete(DeleteBehavior.NoAction);
    }
}
