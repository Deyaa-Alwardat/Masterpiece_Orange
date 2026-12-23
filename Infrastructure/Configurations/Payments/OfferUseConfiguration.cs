using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class OfferUseConfiguration : IEntityTypeConfiguration<OfferUse>
{
    public void Configure(EntityTypeBuilder<OfferUse> entity)
    {
        // A successful paid item can use one discount exactly once.
        entity.ToTable("offer_uses", table =>
        {
            table.HasCheckConstraint("CK_offer_uses_one_target", "([booking_id] IS NULL AND [consultation_id] IS NOT NULL) OR ([booking_id] IS NOT NULL AND [consultation_id] IS NULL)");
            table.HasCheckConstraint("CK_offer_uses_discount", "[discount_amount] > 0");
            table.HasCheckConstraint("CK_offer_uses_status", "[status] IN ('used', 'released')");
        });
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
        entity.Property(item => item.UserId).HasColumnName("user_id").IsRequired();
        entity.Property(item => item.CompanyId).HasColumnName("company_id");
        entity.Property(item => item.OfferId).HasColumnName("offer_id").IsRequired();
        entity.Property(item => item.CouponId).HasColumnName("coupon_id");
        entity.Property(item => item.BookingId).HasColumnName("booking_id");
        entity.Property(item => item.ConsultationId).HasColumnName("consultation_id");
        entity.Property(item => item.Code).HasColumnName("code").HasMaxLength(30).IsUnicode(false).IsRequired();
        entity.Property(item => item.DiscountAmount).HasColumnName("discount_amount").HasPrecision(10, 2).IsRequired();
        entity.Property(item => item.Status).HasColumnName("status").HasMaxLength(10).HasDefaultValue("used").IsRequired();
        entity.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(item => item.ReleasedAt).HasColumnName("released_at").HasColumnType("datetime2");
        entity.HasOne<User>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Offer>().WithMany().HasForeignKey(item => item.OfferId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Coupon>().WithMany().HasForeignKey(item => item.CouponId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Booking>().WithMany().HasForeignKey(item => item.BookingId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Consultation>().WithMany().HasForeignKey(item => item.ConsultationId).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(item => item.BookingId).IsUnique().HasFilter("[booking_id] IS NOT NULL");
        entity.HasIndex(item => item.ConsultationId).IsUnique().HasFilter("[consultation_id] IS NOT NULL");
        entity.HasIndex(item => new { item.OfferId, item.Status });
        entity.HasIndex(item => new { item.UserId, item.OfferId, item.Status });
        entity.HasIndex(item => new { item.CompanyId, item.OfferId, item.Status });
    }
}
