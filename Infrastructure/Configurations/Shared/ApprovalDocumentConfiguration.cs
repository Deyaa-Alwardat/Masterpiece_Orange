using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class ApprovalDocumentConfiguration : IEntityTypeConfiguration<ApprovalDocument>
{
    public void Configure(EntityTypeBuilder<ApprovalDocument> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("approval_documents", table =>
        {
        });
        entity.HasKey(x => x.Id).HasName("PK_approval_documents");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.ApprovalId).HasColumnName("approval_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.DocumentType).HasColumnName("document_type").HasMaxLength(60);
        entity.Property(x => x.FileName).HasColumnName("file_name").HasColumnType("nvarchar(80)").HasMaxLength(80).IsRequired();
        entity.Property(x => x.MimeType).HasColumnName("mime_type").HasColumnType("varchar(60)").HasMaxLength(60).IsUnicode(false);
        entity.Property(x => x.SizeBytes).HasColumnName("size_bytes").HasColumnType("int");
        entity.Property(x => x.StorageUrl).HasColumnName("storage_url").HasColumnType("varchar(300)").HasMaxLength(300).IsUnicode(false);
        entity.HasOne<ApprovalRequest>().WithMany().HasForeignKey(x => x.ApprovalId).HasConstraintName("FK_approval_documents_approval_id").OnDelete(DeleteBehavior.Cascade);
    }
}
