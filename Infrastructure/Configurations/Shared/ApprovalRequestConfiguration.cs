using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class ApprovalRequestConfiguration : IEntityTypeConfiguration<ApprovalRequest>
{
    public void Configure(EntityTypeBuilder<ApprovalRequest> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("approval_requests", table =>
        {
            table.HasCheckConstraint("CK_approval_requests_kind", "kind IN ('space', 'expert', 'company', 'verification')");
            table.HasCheckConstraint("CK_approval_requests_status", "status IN ('pending', 'approved', 'rejected', 'withdrawn')");
            table.HasCheckConstraint("CK_approval_requests_one_target", "(CASE WHEN space_id IS NULL THEN 0 ELSE 1 END + CASE WHEN expert_id IS NULL THEN 0 ELSE 1 END + CASE WHEN company_id IS NULL THEN 0 ELSE 1 END) <= 1");
        });
        entity.HasKey(x => x.Id).HasName("PK_approval_requests");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.SubmittedBy).HasColumnName("submitted_by").HasColumnType("int").IsRequired();
        entity.Property(x => x.DecidedBy).HasColumnName("decided_by").HasColumnType("int");
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int");
        entity.Property(x => x.ExpertId).HasColumnName("expert_id").HasColumnType("int");
        entity.Property(x => x.CompanyId).HasColumnName("company_id").HasColumnType("int");
        entity.Property(x => x.Kind).HasColumnName("kind").HasColumnType("nvarchar(15)").HasMaxLength(15).IsRequired();
        entity.Property(x => x.DocType).HasColumnName("doc_type").HasColumnType("nvarchar(60)").HasMaxLength(60);
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("pending");
        entity.Property(x => x.Note).HasColumnName("note").HasColumnType("nvarchar(300)").HasMaxLength(300);
        entity.Property(x => x.SubmittedAt).HasColumnName("submitted_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(x => x.DecidedAt).HasColumnName("decided_at").HasColumnType("datetime2");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.SubmittedBy).HasConstraintName("FK_approval_requests_submitted_by").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedBy).HasConstraintName("FK_approval_requests_decided_by").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_approval_requests_space_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Expert>().WithMany().HasForeignKey(x => x.ExpertId).HasConstraintName("FK_approval_requests_expert_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).HasConstraintName("FK_approval_requests_company_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(x => new { x.Status, x.SubmittedAt }).HasDatabaseName("IX_approval_status");
    }
}
