using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("coupons", table =>
        {
            table.HasCheckConstraint("CK_coupons_status", "status IN ('unused', 'used', 'expired', 'void')");
        });
        entity.HasKey(x => x.Id).HasName("PK_coupons");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.OfferId).HasColumnName("offer_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Code).HasColumnName("code").HasColumnType("varchar(30)").HasMaxLength(30).IsUnicode(false).IsRequired();
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("unused");
        entity.Property(x => x.ExpiresAt).HasColumnName("expires_at").HasColumnType("date");
        entity.Property(x => x.UsedAt).HasColumnName("used_at").HasColumnType("datetime2");
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UQ_coupons_code");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_coupons_user_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Offer>().WithMany().HasForeignKey(x => x.OfferId).HasConstraintName("FK_coupons_offer_id").OnDelete(DeleteBehavior.NoAction);
    }
}
