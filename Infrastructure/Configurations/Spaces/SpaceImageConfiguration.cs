using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Spaces;

public sealed class SpaceImageConfiguration : IEntityTypeConfiguration<SpaceImage>
{
    public void Configure(EntityTypeBuilder<SpaceImage> entity)
    {
        entity.ToTable("space_images", t => {
            t.HasCheckConstraint("CK_space_images_kind", "kind IN ('photo', 'floor')");
            t.HasCheckConstraint("CK_space_images_cover", "is_cover = 0 OR kind = 'photo'");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id).HasColumnName("id");
        entity.Property(x => x.SpaceId).HasColumnName("space_id");
        entity.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
        entity.Property(x => x.IsCover).HasColumnName("is_cover").HasDefaultValue(false);
        entity.HasIndex(x => x.SpaceId).IsUnique().HasFilter("[is_cover] = 1").HasDatabaseName("UX_space_images_cover");
        entity.Property(x => x.Content).HasColumnName("content").IsRequired();
        entity.Property(x => x.CreatedAt).HasColumnName("created_at");
        entity.HasIndex(x => new { x.SpaceId, x.Kind });
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).OnDelete(DeleteBehavior.Cascade);
    }
}
