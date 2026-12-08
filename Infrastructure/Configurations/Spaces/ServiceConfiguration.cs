using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Spaces;

public class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("services", table =>
        {
            table.HasCheckConstraint("CK_services_kind", "kind IN ('addon', 'desk_service')");
        });
        entity.HasKey(x => x.Id).HasName("PK_services");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.Code).HasColumnName("code").HasColumnType("varchar(30)").HasMaxLength(30).IsUnicode(false).IsRequired();
        entity.Property(x => x.Name).HasColumnName("name").HasColumnType("nvarchar(60)").HasMaxLength(60).IsRequired();
        entity.Property(x => x.Kind).HasColumnName("kind").HasColumnType("nvarchar(15)").HasMaxLength(15).IsRequired().HasDefaultValue("addon");
        entity.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UQ_services_code");
    }
}
