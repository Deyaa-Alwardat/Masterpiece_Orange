using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.AI;

public class FavoriteExpertConfiguration : IEntityTypeConfiguration<FavoriteExpert>
{
    public void Configure(EntityTypeBuilder<FavoriteExpert> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("favorite_experts", table =>
        {
        });
        entity.HasKey(x => new { x.UserId, x.ExpertId }).HasName("PK_favorite_experts");
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.ExpertId).HasColumnName("expert_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.SavedAt).HasColumnName("saved_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_favorite_experts_user_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Expert>().WithMany().HasForeignKey(x => x.ExpertId).HasConstraintName("FK_favorite_experts_expert_id").OnDelete(DeleteBehavior.Cascade);
    }
}
