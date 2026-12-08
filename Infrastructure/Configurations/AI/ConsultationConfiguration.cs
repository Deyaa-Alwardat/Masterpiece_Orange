using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.AI;

public class ConsultationConfiguration : IEntityTypeConfiguration<Consultation>
{
    public void Configure(EntityTypeBuilder<Consultation> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("consultations", table =>
        {
            table.HasCheckConstraint("CK_consultations_payer", "payer IN ('user', 'company')");
            table.HasCheckConstraint("CK_consultations_discount_amount_rule", "discount_amount >= 0");
            table.HasCheckConstraint("CK_consultations_mode", "mode IN ('space', 'online')");
            table.HasCheckConstraint("CK_consultations_status", "status IN ('requested', 'approved', 'confirmed', 'completed', 'declined', 'cancelled')");
            table.HasCheckConstraint("CK_consultations_base_fee_rule", "base_fee >= 0");
            table.HasCheckConstraint("CK_consultations_total_fee_rule", "total_fee >= 0");
            table.HasCheckConstraint("CK_consultations_cancel_penalty_rule", "cancel_penalty >= 0");
            table.HasCheckConstraint("CK_consultations_cancel_reason", "cancel_reason IS NULL OR cancel_reason IN ('late', 'noshow')");
            table.HasCheckConstraint("CK_consultations_payment_status", "payment_status IN ('unpaid', 'paid', 'invoiced', 'refunded')");
            table.HasCheckConstraint("CK_consultations_payment_method", "payment_method IN ('wallet', 'invoice')");
            table.HasCheckConstraint("CK_consultations_company_bills_by_invoice", "company_id IS NULL OR payment_method IS NULL OR payment_method = 'invoice'");
        });
        entity.HasKey(x => x.Id).HasName("PK_consultations");
        entity.Property(x => x.RowVersion).HasColumnName("row_version").IsRowVersion();
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.CompanyId).HasColumnName("company_id").HasColumnType("int");
        entity.Property(x => x.BookedBy).HasColumnName("booked_by").HasColumnType("nvarchar(100)").HasMaxLength(100);
        entity.Property(x => x.Payer).HasColumnName("payer").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("user");
        entity.Property(x => x.CouponId).HasColumnName("coupon_id").HasColumnType("int");
        entity.Property(x => x.DiscountAmount).HasColumnName("discount_amount").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.ExpertId).HasColumnName("expert_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int");
        entity.Property(x => x.SessionDate).HasColumnName("session_date").HasColumnType("date").IsRequired();
        entity.Property(x => x.SessionTime).HasColumnName("session_time").HasColumnType("time").IsRequired();
        entity.Property(x => x.Mode).HasColumnName("mode").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("online");
        entity.Property(x => x.MeetingRoomCode).HasColumnName("meeting_room_code").HasColumnType("varchar(50)").HasMaxLength(50).IsUnicode(false);
        entity.Property(x => x.Topic).HasColumnName("topic").HasColumnType("nvarchar(300)").HasMaxLength(300).IsRequired();
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(15)").HasMaxLength(15).IsRequired().HasDefaultValue("requested");
        entity.Property(x => x.BaseFee).HasColumnName("base_fee").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired();
        entity.Property(x => x.ServiceFee).HasColumnName("service_fee").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.ExpertCommission).HasColumnName("expert_commission").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.CancelPenalty).HasColumnName("cancel_penalty").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.CancellationReason).HasColumnName("cancel_reason").HasColumnType("varchar(10)").HasMaxLength(10).IsUnicode(false);
        entity.Property(x => x.TotalFee).HasColumnName("total_fee").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired();
        entity.Property(x => x.PaymentStatus).HasColumnName("payment_status").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("unpaid");
        entity.Property(x => x.PaymentMethod).HasColumnName("payment_method").HasColumnType("nvarchar(10)").HasMaxLength(10);
        entity.Property(x => x.ApprovedAt).HasColumnName("approved_at").HasColumnType("datetime2");
        entity.Property(x => x.PayBy).HasColumnName("pay_by").HasColumnType("datetime2");
        entity.Property(x => x.PaidAt).HasColumnName("paid_at").HasColumnType("datetime2");
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_consultations_user_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).HasConstraintName("FK_consultations_company_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Expert>().WithMany().HasForeignKey(x => x.ExpertId).HasConstraintName("FK_consultations_expert_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_consultations_space_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Coupon>().WithMany().HasForeignKey(x => x.CouponId).HasConstraintName("FK_consultations_coupon_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(x => new { x.ExpertId, x.SessionDate, x.SessionTime }).IsUnique()
            .HasFilter("[status] IN ('requested', 'approved', 'confirmed', 'completed')")
            .HasDatabaseName("UX_consultations_expert_slot");
        entity.HasIndex(x => new { x.ExpertId, x.SessionDate }).HasDatabaseName("IX_consultations_expert_date");
        entity.HasIndex(x => x.MeetingRoomCode).IsUnique().HasFilter("[meeting_room_code] IS NOT NULL").HasDatabaseName("UQ_consultations_meeting_room_code");
    }
}
