using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public sealed class PayPalPaymentConfiguration : IEntityTypeConfiguration<PayPalPayment>
{
    public void Configure(EntityTypeBuilder<PayPalPayment> entity)
    {
        entity.ToTable("paypal_payments");
        entity.HasKey(p => p.Id);
        entity.Property(p => p.SecurityStamp).HasMaxLength(100);
        entity.Property(p => p.Environment).HasMaxLength(10);
        entity.Property(p => p.MerchantId).HasMaxLength(64);
        entity.HasIndex(p => new { p.Status, p.NextCheckAt });
        entity.Property(p => p.Status).HasMaxLength(20);
        entity.Property(p => p.OrderId).HasMaxLength(64);
        entity.Property(p => p.CaptureId).HasMaxLength(64);
        entity.Property(p => p.AmountJod).HasPrecision(10, 2);
        entity.Property(p => p.AmountUsd).HasPrecision(10, 2);
        entity.Property(p => p.UsdPerJod).HasPrecision(10, 6);
        entity.HasIndex(p => new { p.UserId, p.RequestId }).IsUnique();
        entity.HasIndex(p => p.OrderId).IsUnique().HasFilter("[OrderId] IS NOT NULL");
        entity.HasIndex(p => p.CaptureId).IsUnique().HasFilter("[CaptureId] IS NOT NULL");
        entity.HasIndex(p => p.WalletTransactionId).IsUnique().HasFilter("[WalletTransactionId] IS NOT NULL");
        entity.HasOne<Core.Entities.Users.User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(p => p.CompanyInvoiceId);
        entity.HasOne<CompanyInvoice>().WithMany().HasForeignKey(p => p.CompanyInvoiceId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Booking>().WithMany().HasForeignKey(p => p.BookingId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Consultation>().WithMany().HasForeignKey(p => p.ConsultationId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<WalletTransaction>().WithMany().HasForeignKey(p => p.WalletTransactionId).OnDelete(DeleteBehavior.NoAction);
    }
}
