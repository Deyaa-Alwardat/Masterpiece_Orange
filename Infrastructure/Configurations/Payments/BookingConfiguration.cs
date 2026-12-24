using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("bookings", table =>
        {
            table.HasCheckConstraint("CK_bookings_payer", "payer IN ('user', 'company')");
            table.HasCheckConstraint("CK_bookings_discount_amount_rule", "discount_amount >= 0");
            table.HasCheckConstraint("CK_bookings_duration_type", "duration_type IN ('daily', 'hourly')");
            table.HasCheckConstraint("CK_bookings_status", "status IN ('pending', 'approved', 'confirmed', 'completed', 'cancelled', 'no_show_grace')");
            table.HasCheckConstraint("CK_bookings_base_fee_rule", "base_fee >= 0");
            table.HasCheckConstraint("CK_bookings_service_fee_rule", "service_fee >= 0");
            table.HasCheckConstraint("CK_bookings_addons_fee_rule", "addons_fee >= 0");
            table.HasCheckConstraint("CK_bookings_total_fee_rule", "total_fee >= 0");
            table.HasCheckConstraint("CK_bookings_payment_status", "payment_status IN ('unpaid', 'paid', 'invoiced', 'refunded')");
            table.HasCheckConstraint("CK_bookings_payment_method", "payment_method IN ('wallet', 'invoice')");
            table.HasCheckConstraint("CK_bookings_end_after_start", "end_time IS NULL OR end_time > start_time");
            table.HasCheckConstraint("CK_bookings_cancel_reason", "cancel_reason IS NULL OR cancel_reason IN ('late', 'noshow', 'timeout')");
            table.HasCheckConstraint("CK_bookings_company_bills_by_invoice", "company_id IS NULL OR payment_method IS NULL OR payment_method = 'invoice'");
        });
        entity.HasKey(x => x.Id).HasName("PK_bookings");
        entity.Property(x => x.RequestId).HasColumnName("request_id");
        entity.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique().HasFilter("[request_id] IS NOT NULL").HasDatabaseName("UQ_bookings_member_request");
        entity.Property(x => x.RowVersion).HasColumnName("row_version").IsRowVersion();
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.CompanyId).HasColumnName("company_id").HasColumnType("int");
        entity.Property(x => x.BookedBy).HasColumnName("booked_by").HasColumnType("nvarchar(100)").HasMaxLength(100);
        entity.Property(x => x.Payer).HasColumnName("payer").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("user");
        entity.Property(x => x.CouponId).HasColumnName("coupon_id").HasColumnType("int");
        entity.Property(x => x.DiscountAmount).HasColumnName("discount_amount").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.BookingDate).HasColumnName("booking_date").HasColumnType("date").IsRequired();
        entity.Property(x => x.DurationType).HasColumnName("duration_type").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("daily");
        entity.Property(x => x.StartTime).HasColumnName("start_time").HasColumnType("time");
        entity.Property(x => x.EndTime).HasColumnName("end_time").HasColumnType("time");
        entity.Property(x => x.People).HasColumnName("people").HasColumnType("int");
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(15)").HasMaxLength(15).IsRequired().HasDefaultValue("pending");
        entity.Property(x => x.BaseFee).HasColumnName("base_fee").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired();
        entity.Property(x => x.ServiceFee).HasColumnName("service_fee").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired();
        entity.Property(x => x.ServiceFeeRate).HasColumnName("service_fee_rate").HasPrecision(9, 4);
        entity.Property(x => x.AddonsFee).HasColumnName("addons_fee").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.TotalFee).HasColumnName("total_fee").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired();
        entity.Property(x => x.OwnerCommission).HasColumnName("owner_commission").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.PaymentStatus).HasColumnName("payment_status").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("unpaid");
        entity.Property(x => x.PaymentMethod).HasColumnName("payment_method").HasColumnType("nvarchar(10)").HasMaxLength(10);
        entity.Property(x => x.CancelPenalty).HasColumnName("cancel_penalty").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.CancellationReason).HasColumnName("cancel_reason").HasColumnType("varchar(10)").HasMaxLength(10).IsUnicode(false);
        entity.Property(x => x.ApprovedAt).HasColumnName("approved_at").HasColumnType("datetime2");
        entity.Property(x => x.ReviewBy).HasColumnName("review_by").HasColumnType("datetime2");
        entity.Property(x => x.ReviewReminderSentAt).HasColumnName("review_reminder_sent_at").HasColumnType("datetime2");
        entity.HasIndex(x=>x.ReviewBy).HasFilter("[status] = 'pending'").HasDatabaseName("IX_bookings_review_by");
        entity.Property(x => x.PayBy).HasColumnName("pay_by").HasColumnType("datetime2");
        entity.Property(x => x.PaidAt).HasColumnName("paid_at").HasColumnType("datetime2");
        entity.Property(x => x.NoShowRecoveryEligible).HasColumnName("no_show_recovery_eligible").HasDefaultValue(false);
        entity.Property(x => x.NoShowDeadline).HasColumnName("no_show_deadline").HasColumnType("datetime2");
        entity.Property(x => x.NoShowRecoveredAt).HasColumnName("no_show_recovered_at").HasColumnType("datetime2");
        entity.HasIndex(x => x.NoShowDeadline).HasFilter("[status] = 'no_show_grace'").HasDatabaseName("IX_bookings_no_show_deadline");
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_bookings_user_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).HasConstraintName("FK_bookings_company_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_bookings_space_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Coupon>().WithMany().HasForeignKey(x => x.CouponId).HasConstraintName("FK_bookings_coupon_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(x => new { x.SpaceId, x.BookingDate }).IncludeProperties(x => x.Status).HasDatabaseName("IX_bookings_space_date");
        entity.HasIndex(x => new { x.UserId, x.Status }).HasDatabaseName("IX_bookings_user_status");
        entity.HasIndex(x => x.PayBy).HasFilter("[status] = 'approved'").HasDatabaseName("IX_bookings_payby");
    }
}
