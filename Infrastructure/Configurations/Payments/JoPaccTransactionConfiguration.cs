using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public sealed class JoPaccTransactionConfiguration : IEntityTypeConfiguration<JoPaccTransaction>
{
    public void Configure(EntityTypeBuilder<JoPaccTransaction> e)
    {
        e.ToTable("jopacc_transactions", t =>
        {
            t.HasCheckConstraint("CK_jopacc_amount", "[amount] BETWEEN 1 AND 2000");
            t.HasCheckConstraint("CK_jopacc_currency", "[currency] = 'JOD'");
            t.HasCheckConstraint("CK_jopacc_status", "[status] IN ('pending','succeeded','failed','cancelled','expired')");
            t.HasCheckConstraint("CK_jopacc_target", "([booking_id] IS NULL OR [consultation_id] IS NULL)");
        });

        e.HasKey(x => x.Id);
        e.Property(x => x.Id).HasColumnName("id");
        e.Property(x => x.RequestId).HasColumnName("request_id");
        e.Property(x => x.TransactionReference).HasColumnName("transaction_reference").HasMaxLength(64).IsRequired();
        e.Property(x => x.UserId).HasColumnName("user_id");
        e.Property(x => x.CompanyId).HasColumnName("company_id");
        e.Property(x => x.BookingId).HasColumnName("booking_id");
        e.Property(x => x.ConsultationId).HasColumnName("consultation_id");
        e.Property(x => x.InvoiceId).HasColumnName("invoice_id");
        e.Property(x => x.SubscriptionPlanCode).HasColumnName("subscription_plan_code").HasMaxLength(30);
        e.Property(x => x.Amount).HasColumnName("amount").HasPrecision(10, 2);
        e.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(12).IsRequired();
        e.Property(x => x.Mode).HasColumnName("mode").HasMaxLength(20).IsRequired();
        e.Property(x => x.DebtorAlias).HasColumnName("debtor_alias").HasMaxLength(60).IsRequired();
        e.Property(x => x.CreditorIban).HasColumnName("creditor_iban").HasMaxLength(40).IsRequired();
        e.Property(x => x.PurposeCode).HasColumnName("purpose_code").HasMaxLength(10).IsRequired();
        e.Property(x => x.MessageId).HasColumnName("message_id").HasMaxLength(80);
        e.Property(x => x.ConfirmationId).HasColumnName("confirmation_id").HasMaxLength(80);
        e.Property(x => x.ErrorCode).HasColumnName("error_code").HasMaxLength(30);
        e.Property(x => x.ErrorMessage).HasColumnName("error_message").HasMaxLength(250);
        e.Property(x => x.WalletTransactionId).HasColumnName("wallet_transaction_id");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        e.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
        e.Property(x => x.RowVersion).HasColumnName("row_version").IsRowVersion();

        e.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique().HasDatabaseName("UQ_jopacc_transactions_user_request");
        e.HasIndex(x => x.TransactionReference).IsUnique().HasDatabaseName("UQ_jopacc_transactions_reference");
        e.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("IX_jopacc_transactions_status_created");

        e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.NoAction);
        e.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.NoAction);
        e.HasOne<Consultation>().WithMany().HasForeignKey(x => x.ConsultationId).OnDelete(DeleteBehavior.NoAction);
        e.HasOne<CompanyInvoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.NoAction);
        e.HasOne<WalletTransaction>().WithMany().HasForeignKey(x => x.WalletTransactionId).OnDelete(DeleteBehavior.NoAction);
    }
}
