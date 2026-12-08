using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class FavoriteSpaceConfiguration : IEntityTypeConfiguration<FavoriteSpace>
{
    public void Configure(EntityTypeBuilder<FavoriteSpace> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("favorite_spaces", table =>
        {
        });
        entity.HasKey(x => new { x.UserId, x.SpaceId }).HasName("PK_favorite_spaces");
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.SavedAt).HasColumnName("saved_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_favorite_spaces_user_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_favorite_spaces_space_id").OnDelete(DeleteBehavior.Cascade);
    }
}
