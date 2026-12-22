using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Spaces;

public class SpaceConfiguration : IEntityTypeConfiguration<Space>
{
    public void Configure(EntityTypeBuilder<Space> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("spaces", table =>
        {
            table.HasCheckConstraint("CK_spaces_daily_price_rule", "daily_price >= 0");
            table.HasCheckConstraint("CK_spaces_hourly_price_rule", "hourly_price >= 0");
            table.HasCheckConstraint("CK_spaces_map_pin", "(map_latitude IS NULL AND map_longitude IS NULL) OR (map_latitude IS NOT NULL AND map_longitude IS NOT NULL AND map_latitude BETWEEN -85 AND 85 AND map_longitude BETWEEN -180 AND 180 AND (map_latitude <> 0 OR map_longitude <> 0))");
            table.HasCheckConstraint("CK_spaces_status", "status IN ('draft', 'pending', 'active', 'paused', 'rejected')");
        });
        entity.Property(x => x.RowVersion).HasColumnName("row_version").IsRowVersion();
        entity.HasIndex(x => x.OwnerId).HasDatabaseName("IX_spaces_owner_id");
        entity.Property(x => x.RequestId).HasColumnName("request_id");
        entity.HasIndex(x => new { x.OwnerId, x.RequestId }).IsUnique().HasFilter("[request_id] IS NOT NULL").HasDatabaseName("UQ_spaces_owner_request");
        entity.HasKey(x => x.Id).HasName("PK_spaces");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.OwnerId).HasColumnName("owner_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Name).HasColumnName("name").HasColumnType("nvarchar(120)").HasMaxLength(120).IsRequired();
        entity.Property(x => x.Area).HasColumnName("area").HasColumnType("nvarchar(80)").HasMaxLength(80).IsRequired();
        entity.Property(x => x.City).HasColumnName("city").HasColumnType("nvarchar(60)").HasMaxLength(60).IsRequired();
        entity.Property(x => x.DailyPrice).HasColumnName("daily_price").HasColumnType("decimal(8,2)").HasPrecision(8, 2).IsRequired();
        entity.Property(x => x.HourlyPrice).HasColumnName("hourly_price").HasColumnType("decimal(8,2)").HasPrecision(8, 2).IsRequired();
        entity.Property(x => x.Address).HasColumnName("address").HasColumnType("nvarchar(200)").HasMaxLength(200);
        entity.Property(x => x.MapLatitude).HasColumnName("map_latitude").HasColumnType("decimal(9,6)").HasPrecision(9, 6);
        entity.Property(x => x.MapLongitude).HasColumnName("map_longitude").HasColumnType("decimal(9,6)").HasPrecision(9, 6);
        entity.Property(x => x.OpeningHours).HasColumnName("opening_hours").HasColumnType("nvarchar(80)").HasMaxLength(80);
        entity.Property(x => x.InstantApproval).HasColumnName("instant_approval").HasColumnType("bit").IsRequired().HasDefaultValue(false);
        entity.Property(x => x.RatingAvg).HasColumnName("rating_avg").HasColumnType("decimal(3,2)").HasPrecision(3, 2);
        entity.Property(x => x.Description).HasColumnName("description").HasColumnType("nvarchar(500)").HasMaxLength(500);
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(20)").HasMaxLength(20).IsRequired().HasDefaultValue("pending");
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerId).HasConstraintName("FK_spaces_owner_id").OnDelete(DeleteBehavior.NoAction);
    }
}
