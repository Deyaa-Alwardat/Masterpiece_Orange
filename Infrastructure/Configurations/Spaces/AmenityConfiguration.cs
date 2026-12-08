using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Spaces;

public class AmenityConfiguration : IEntityTypeConfiguration<Amenity>
{
    public void Configure(EntityTypeBuilder<Amenity> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("amenities", table =>
        {
        });
        entity.HasKey(x => x.Id).HasName("PK_amenities");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.Code).HasColumnName("code").HasColumnType("varchar(30)").HasMaxLength(30).IsUnicode(false).IsRequired();
        entity.Property(x => x.Label).HasColumnName("label").HasColumnType("nvarchar(60)").HasMaxLength(60).IsRequired();
        entity.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UQ_amenities_code");
    }
}
