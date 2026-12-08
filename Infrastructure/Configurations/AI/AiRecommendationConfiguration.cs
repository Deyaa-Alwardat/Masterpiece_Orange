using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.AI;

public class AiRecommendationConfiguration : IEntityTypeConfiguration<AiRecommendation>
{
    public void Configure(EntityTypeBuilder<AiRecommendation> entity)
    {
        // A recommendation must point to exactly one supported result type.
        entity.ToTable("ai_recommendations", table =>
        {
            table.HasCheckConstraint("CK_ai_recommendations_one_target", "([space_id] IS NULL AND [expert_id] IS NOT NULL) OR ([space_id] IS NOT NULL AND [expert_id] IS NULL)");
            table.HasCheckConstraint("CK_ai_recommendations_score", "[score] BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_ai_recommendations_rank", "[rank] > 0");
        });
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
        entity.Property(item => item.QueryId).HasColumnName("query_id").IsRequired();
        entity.Property(item => item.SpaceId).HasColumnName("space_id");
        entity.Property(item => item.ExpertId).HasColumnName("expert_id");
        entity.Property(item => item.Rank).HasColumnName("rank").IsRequired();
        entity.Property(item => item.Score).HasColumnName("score").HasPrecision(5, 2).IsRequired();
        entity.Property(item => item.Reason).HasColumnName("reason").HasMaxLength(500).IsRequired();
        entity.HasOne<AiQuery>().WithMany().HasForeignKey(item => item.QueryId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Space>().WithMany().HasForeignKey(item => item.SpaceId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Expert>().WithMany().HasForeignKey(item => item.ExpertId).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(item => new { item.QueryId, item.Rank }).IsUnique();
    }
}
