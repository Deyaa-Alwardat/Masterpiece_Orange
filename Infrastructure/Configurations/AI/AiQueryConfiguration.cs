using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.AI;

public class AiQueryConfiguration : IEntityTypeConfiguration<AiQuery>
{
    public void Configure(EntityTypeBuilder<AiQuery> entity)
    {
        // Keep every AI request tied to the member who submitted it.
        entity.ToTable("ai_queries", table =>
            table.HasCheckConstraint("CK_ai_queries_status", "[status] IN ('queued', 'running', 'completed', 'failed')"));
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
        entity.Property(item => item.UserId).HasColumnName("user_id").IsRequired();
        entity.Property(item => item.Purpose).HasColumnName("purpose").HasMaxLength(30).IsRequired();
        entity.Property(item => item.Prompt).HasColumnName("prompt").HasMaxLength(2000).IsRequired();
        entity.Property(item => item.InputJson).HasColumnName("input_json").HasColumnType("nvarchar(max)");
        entity.Property(item => item.Provider).HasColumnName("provider").HasMaxLength(60).IsUnicode(false);
        entity.Property(item => item.Model).HasColumnName("model").HasMaxLength(80).IsUnicode(false);
        entity.Property(item => item.Status).HasColumnName("status").HasMaxLength(12).HasDefaultValue("queued").IsRequired();
        entity.Property(item => item.Error).HasColumnName("error").HasMaxLength(500);
        entity.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(item => item.CompletedAt).HasColumnName("completed_at").HasColumnType("datetime2");
        entity.HasOne<User>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
        entity.HasIndex(item => new { item.UserId, item.CreatedAt });
    }
}
