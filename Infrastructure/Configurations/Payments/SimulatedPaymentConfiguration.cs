using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public sealed class SimulatedPaymentConfiguration : IEntityTypeConfiguration<SimulatedPayment>
{
    public void Configure(EntityTypeBuilder<SimulatedPayment> e)
    {
        e.ToTable("simulated_payments", t =>
        {
            t.HasCheckConstraint("CK_simulated_payment_amount", "[amount] BETWEEN 1 AND 2000");
            t.HasCheckConstraint("CK_simulated_payment_provider", "[provider] IN ('card','orange_money','cliq')");
            t.HasCheckConstraint("CK_simulated_payment_status", "[status] IN ('pending','succeeded','failed','cancelled','expired')");
            t.HasCheckConstraint("CK_simulated_payment_target", "[booking_id] IS NULL OR [consultation_id] IS NULL");
            t.HasCheckConstraint("CK_simulated_payment_result", "([status]='pending' AND [completed_at] IS NULL AND [wallet_transaction_id] IS NULL) OR ([status]='succeeded' AND [completed_at] IS NOT NULL AND [wallet_transaction_id] IS NOT NULL) OR ([status] IN ('failed','cancelled','expired') AND [completed_at] IS NOT NULL AND [wallet_transaction_id] IS NULL)");
        });
        e.HasKey(x => x.Id);
        e.Property(x => x.Id).HasColumnName("id");
        e.Property(x => x.RequestId).HasColumnName("request_id");
        e.Property(x => x.UserId).HasColumnName("user_id");
        e.Property(x => x.SecurityStamp).HasColumnName("security_stamp").HasMaxLength(100);
        e.Property(x => x.Provider).HasColumnName("provider").HasMaxLength(20);
        e.Property(x => x.Amount).HasColumnName("amount").HasPrecision(10, 2);
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(12);
        e.Property(x => x.BookingId).HasColumnName("booking_id");
        e.Property(x => x.ConsultationId).HasColumnName("consultation_id");
        e.Property(x => x.TargetVersion).HasColumnName("target_version").HasMaxLength(8);
        e.Property(x => x.WalletTransactionId).HasColumnName("wallet_transaction_id");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        e.Property(x => x.CompletedAt).HasColumnName("completed_at");
        e.Property(x => x.RowVersion).HasColumnName("row_version").IsRowVersion();
        e.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
        e.HasIndex(x => x.WalletTransactionId).IsUnique().HasFilter("[wallet_transaction_id] IS NOT NULL");
        e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        e.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.NoAction);
        e.HasOne<Consultation>().WithMany().HasForeignKey(x => x.ConsultationId).OnDelete(DeleteBehavior.NoAction);
        e.HasOne<WalletTransaction>().WithMany().HasForeignKey(x => x.WalletTransactionId).OnDelete(DeleteBehavior.NoAction);
    }
}
