using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class CompanyInvoiceLineConfiguration : IEntityTypeConfiguration<CompanyInvoiceLine>
{
    public void Configure(EntityTypeBuilder<CompanyInvoiceLine> entity)
    {
        // Invoice lines snapshot the amount billed at the time the invoice is issued.
        entity.ToTable("company_invoice_lines", table =>
        {
            table.HasCheckConstraint("CK_company_invoice_lines_one_target", "(CASE WHEN [booking_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [consultation_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [subscription_id] IS NULL THEN 0 ELSE 1 END) = 1");
            table.HasCheckConstraint("CK_company_invoice_lines_amount", "[amount] >= 0");
        });
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
        entity.Property(item => item.InvoiceId).HasColumnName("invoice_id").IsRequired();
        entity.Property(item => item.BookingId).HasColumnName("booking_id");
        entity.Property(item => item.ConsultationId).HasColumnName("consultation_id");
        entity.Property(item => item.SubscriptionId).HasColumnName("subscription_id");
        entity.Property(item => item.Description).HasColumnName("description").HasMaxLength(200).IsRequired();
        entity.Property(item => item.Amount).HasColumnName("amount").HasPrecision(10, 2).IsRequired();
        entity.HasOne<CompanyInvoice>().WithMany().HasForeignKey(item => item.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Booking>().WithMany().HasForeignKey(item => item.BookingId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Consultation>().WithMany().HasForeignKey(item => item.ConsultationId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Subscription>().WithMany().HasForeignKey(item => item.SubscriptionId).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(item => item.BookingId).IsUnique().HasFilter("[booking_id] IS NOT NULL");
        entity.HasIndex(item => item.ConsultationId).IsUnique().HasFilter("[consultation_id] IS NOT NULL");
        entity.HasIndex(item => item.SubscriptionId).IsUnique().HasFilter("[subscription_id] IS NOT NULL");
    }
}
