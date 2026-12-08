using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.AI;
public sealed class ConsultationNoteConfiguration : IEntityTypeConfiguration<ConsultationNote>
{
    public void Configure(EntityTypeBuilder<ConsultationNote> e)
    {
        e.ToTable("consultation_notes"); e.HasKey(n=>n.ConsultationId);
        e.Property(n=>n.ConsultationId).HasColumnName("consultation_id").ValueGeneratedNever();
        e.HasOne<Consultation>().WithOne().HasForeignKey<ConsultationNote>(n=>n.ConsultationId).OnDelete(DeleteBehavior.Cascade);
        e.Property(n=>n.RawNotes).HasColumnName("raw_notes").HasMaxLength(6000);
        e.Property(n=>n.PreparationJson).HasColumnName("preparation_json").HasColumnType("nvarchar(max)");
        e.Property(n=>n.PreparationSource).HasColumnName("preparation_source").HasMaxLength(64);
        e.Property(n=>n.DraftJson).HasColumnName("draft_json").HasColumnType("nvarchar(max)");
        e.Property(n=>n.DraftModel).HasColumnName("draft_model").HasMaxLength(80);
        e.Property(n=>n.PublishedJson).HasColumnName("published_json").HasColumnType("nvarchar(max)");
        e.Property(n=>n.PublishedRevision).HasColumnName("published_revision");
        e.Property(n=>n.PublishedAt).HasColumnName("published_at");
        e.Property(n=>n.UpdatedAt).HasColumnName("updated_at");
        e.Property(n=>n.RowVersion).HasColumnName("row_version").IsRowVersion();
    }
}
