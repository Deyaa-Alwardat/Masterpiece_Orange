using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Spaces;

public class SpaceServiceConfiguration : IEntityTypeConfiguration<SpaceService>
{
    public void Configure(EntityTypeBuilder<SpaceService> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("space_services", table =>
        {
            table.HasCheckConstraint("CK_space_services_price_rule", "price >= 0");
        });
        entity.HasKey(x => new { x.SpaceId, x.ServiceId }).HasName("PK_space_services");
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.ServiceId).HasColumnName("service_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Price).HasColumnName("price").HasColumnType("decimal(6,2)").HasPrecision(6, 2).IsRequired().HasDefaultValue(0);
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_space_services_space_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId).HasConstraintName("FK_space_services_service_id").OnDelete(DeleteBehavior.Cascade);
    }
}
