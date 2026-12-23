using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class PayoutConfiguration : IEntityTypeConfiguration<Payout>
{
    public void Configure(EntityTypeBuilder<Payout> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("payouts", table =>
        {
            table.HasCheckConstraint("CK_payouts_amount_rule", "amount > 0");
            table.HasCheckConstraint("CK_payouts_status", "status IN ('requested', 'approved', 'paid', 'rejected')");
        });
        entity.HasKey(x => x.Id).HasName("PK_payouts");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Amount).HasColumnName("amount").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired();
        entity.Property(x => x.Method).HasColumnName("method").HasColumnType("nvarchar(60)").HasMaxLength(60).IsRequired();
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("requested");
        entity.Property(x => x.Note).HasColumnName("note").HasColumnType("nvarchar(200)").HasMaxLength(200);
        entity.Property(x => x.RequestedAt).HasColumnName("requested_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(x => x.ResolvedAt).HasColumnName("resolved_at").HasColumnType("datetime2");
        entity.Property(x => x.ClientRequestId).HasColumnName("client_request_id");
        entity.Property(x => x.PayPalRecipient).HasColumnName("paypal_recipient").HasMaxLength(254);
        entity.Property(x => x.PayPalRequestKey).HasColumnName("paypal_request_key");
        entity.Property(x => x.PayPalAmountUsd).HasColumnName("paypal_amount_usd").HasPrecision(12, 2);
        entity.Property(x => x.PayPalMerchantId).HasColumnName("paypal_merchant_id").HasMaxLength(64);
        entity.Property(x => x.PayPalBatchId).HasColumnName("paypal_batch_id").HasMaxLength(64);
        entity.Property(x => x.PayPalItemId).HasColumnName("paypal_item_id").HasMaxLength(64);
        entity.Property(x => x.PayPalState).HasColumnName("paypal_state").HasMaxLength(32);
        entity.Property(x => x.PayPalApprovedAt).HasColumnName("paypal_approved_at");
        entity.Property(x => x.PayPalNextCheckAt).HasColumnName("paypal_next_check_at");
        entity.HasIndex(x => x.PayPalRequestKey).IsUnique().HasFilter("[paypal_request_key] IS NOT NULL");
        entity.HasIndex(x => x.UserId);
        entity.HasIndex(x => new { x.UserId, x.ClientRequestId }).IsUnique()
            .HasFilter("[client_request_id] IS NOT NULL").HasDatabaseName("UX_payouts_user_request");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_payouts_user_id").OnDelete(DeleteBehavior.NoAction);
    }
}
