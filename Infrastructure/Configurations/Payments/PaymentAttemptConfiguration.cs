using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class PaymentAttemptConfiguration : IEntityTypeConfiguration<PaymentAttempt>
{
    public void Configure(EntityTypeBuilder<PaymentAttempt> entity)
    {
        // The idempotency key stops payment retries from creating duplicate charges.
        entity.ToTable("payment_attempts", table =>
        {
            table.HasCheckConstraint("CK_payment_attempts_one_target", "(CASE WHEN [booking_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [consultation_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [invoice_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [subscription_id] IS NULL THEN 0 ELSE 1 END) = 1");
            table.HasCheckConstraint("CK_payment_attempts_amount", "[amount] > 0");
            table.HasCheckConstraint("CK_payment_attempts_status", "[status] IN ('pending', 'succeeded', 'failed', 'cancelled', 'refunded')");
        });
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
        entity.Property(item => item.UserId).HasColumnName("user_id").IsRequired();
        entity.Property(item => item.BookingId).HasColumnName("booking_id");
        entity.Property(item => item.ConsultationId).HasColumnName("consultation_id");
        entity.Property(item => item.InvoiceId).HasColumnName("invoice_id");
        entity.Property(item => item.SubscriptionId).HasColumnName("subscription_id");
        entity.Property(item => item.Provider).HasColumnName("provider").HasMaxLength(30).IsUnicode(false).IsRequired();
        entity.Property(item => item.ExternalPaymentId).HasColumnName("external_payment_id").HasMaxLength(100).IsUnicode(false);
        entity.Property(item => item.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(64).IsUnicode(false).IsRequired();
        entity.Property(item => item.Amount).HasColumnName("amount").HasPrecision(10, 2).IsRequired();
        entity.Property(item => item.Currency).HasColumnName("currency").HasMaxLength(3).IsUnicode(false).HasDefaultValue("JOD");
        entity.Property(item => item.Status).HasColumnName("status").HasMaxLength(10).HasDefaultValue("pending").IsRequired();
        entity.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(item => item.UpdatedAt).HasColumnName("updated_at").HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(item => item.CompletedAt).HasColumnName("completed_at").HasColumnType("datetime2");
        entity.HasOne<User>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Booking>().WithMany().HasForeignKey(item => item.BookingId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Consultation>().WithMany().HasForeignKey(item => item.ConsultationId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<CompanyInvoice>().WithMany().HasForeignKey(item => item.InvoiceId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Subscription>().WithMany().HasForeignKey(item => item.SubscriptionId).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(item => item.IdempotencyKey).IsUnique();
        entity.HasIndex(item => new { item.Provider, item.ExternalPaymentId }).IsUnique()
            .HasFilter("[external_payment_id] IS NOT NULL");
        entity.HasIndex(item => new { item.UserId, item.CreatedAt });
    }
}
