using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class SettingConfiguration : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("settings", table =>
        {
        });
        entity.HasKey(x => x.Name).HasName("PK_settings");
        entity.Property(x => x.Name).HasColumnName("name").HasColumnType("varchar(50)").HasMaxLength(50).IsUnicode(false).IsRequired();
        entity.Property(x => x.Value).HasColumnName("value").HasColumnType("nvarchar(200)").HasMaxLength(200).IsRequired();
        entity.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
    }
}
