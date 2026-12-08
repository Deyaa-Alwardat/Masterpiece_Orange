using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Spaces;

public sealed class SpaceFloorPlanConfiguration : IEntityTypeConfiguration<SpaceFloorPlan>
{
    public void Configure(EntityTypeBuilder<SpaceFloorPlan> e)
    {
        e.ToTable("space_floor_plans", t => t.HasCheckConstraint("CK_space_floor_plan_size", "[width] BETWEEN 10 AND 100 AND [depth] BETWEEN 8 AND 100"));
        e.HasKey(p => p.SpaceId);
        e.Property(p => p.SpaceId).HasColumnName("space_id").ValueGeneratedNever();
        e.Property(p => p.ImageId).HasColumnName("image_id");
        e.Property(p => p.Width).HasColumnName("width").HasPrecision(6, 2);
        e.Property(p => p.Depth).HasColumnName("depth").HasPrecision(6, 2);
        e.Property(p => p.RowVersion).HasColumnName("row_version").IsRowVersion();
        e.Property(p => p.UpdatedAt).HasColumnName("updated_at");
        e.HasOne<Space>().WithOne().HasForeignKey<SpaceFloorPlan>(p => p.SpaceId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne<SpaceImage>().WithMany().HasForeignKey(p => p.ImageId).OnDelete(DeleteBehavior.NoAction);
    }
}
