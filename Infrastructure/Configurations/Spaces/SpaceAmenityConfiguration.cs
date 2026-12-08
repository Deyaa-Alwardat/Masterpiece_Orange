using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Spaces;

public class SpaceAmenityConfiguration : IEntityTypeConfiguration<SpaceAmenity>
{
    public void Configure(EntityTypeBuilder<SpaceAmenity> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("space_amenities", table =>
        {
        });
        entity.HasKey(x => new { x.SpaceId, x.AmenityId }).HasName("PK_space_amenities");
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.AmenityId).HasColumnName("amenity_id").HasColumnType("int").IsRequired();
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_space_amenities_space_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Amenity>().WithMany().HasForeignKey(x => x.AmenityId).HasConstraintName("FK_space_amenities_amenity_id").OnDelete(DeleteBehavior.Cascade);
    }
}
