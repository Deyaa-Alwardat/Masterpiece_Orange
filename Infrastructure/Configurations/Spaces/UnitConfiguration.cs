using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Spaces;

public class UnitConfiguration : IEntityTypeConfiguration<Unit>
{
    public void Configure(EntityTypeBuilder<Unit> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("units", table =>
        {
            table.HasCheckConstraint("CK_units_unit_type", "unit_type IN ('desk', 'private', 'team')");
            table.HasCheckConstraint("CK_units_zone", "zone IN ('quiet', 'social')");
            table.HasCheckConstraint("CK_units_capacity_rule", "capacity >= 1");
            table.HasCheckConstraint("CK_units_plan_position", "([plan_x] IS NULL AND [plan_y] IS NULL) OR ([plan_x] IS NOT NULL AND [plan_y] IS NOT NULL AND [plan_x] BETWEEN 0 AND 1 AND [plan_y] BETWEEN 0 AND 1)");
        });
        entity.Property(x => x.RowVersion).HasColumnName("row_version").IsRowVersion();
        entity.HasKey(x => x.Id).HasName("PK_units");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Code).HasColumnName("code").HasColumnType("varchar(10)").HasMaxLength(10).IsUnicode(false).IsRequired();
        entity.Property(x => x.UnitType).HasColumnName("unit_type").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("desk");
        entity.Property(x => x.Name).HasColumnName("name").HasColumnType("nvarchar(60)").HasMaxLength(60);
        entity.Property(x => x.Zone).HasColumnName("zone").HasColumnType("nvarchar(10)").HasMaxLength(10);
        entity.Property(x => x.Capacity).HasColumnName("capacity").HasColumnType("int").IsRequired().HasDefaultValue(1);
        entity.Property(x => x.DailyPrice).HasColumnName("daily_price").HasColumnType("decimal(8,2)").HasPrecision(8, 2);
        entity.Property(x => x.HourlyPrice).HasColumnName("hourly_price").HasColumnType("decimal(8,2)").HasPrecision(8, 2);
        entity.Property(x => x.IsBlocked).HasColumnName("is_blocked").HasColumnType("bit").IsRequired().HasDefaultValue(false);
        entity.Property(x => x.PlanX).HasColumnName("plan_x").HasPrecision(7, 6);
        entity.Property(x => x.PlanY).HasColumnName("plan_y").HasPrecision(7, 6);
        entity.HasIndex(x => new { x.SpaceId, x.Code }).IsUnique().HasDatabaseName("UQ_units_space_id_code");
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_units_space_id").OnDelete(DeleteBehavior.Cascade);
    }
}
