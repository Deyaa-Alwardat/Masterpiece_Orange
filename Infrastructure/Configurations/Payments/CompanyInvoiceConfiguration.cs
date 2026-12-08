using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class CompanyInvoiceConfiguration : IEntityTypeConfiguration<CompanyInvoice>
{
    public void Configure(EntityTypeBuilder<CompanyInvoice> entity)
    {
        // Each issued invoice is immutable in scope and can cover one or more billable items.
        entity.ToTable("company_invoices", table =>
        {
            table.HasCheckConstraint("CK_company_invoices_period", "[period_end] > [period_start]");
            table.HasCheckConstraint("CK_company_invoices_total", "[total] >= 0");
            table.HasCheckConstraint("CK_company_invoices_status", "[status] IN ('draft', 'issued', 'paid', 'overdue', 'cancelled')");
        });
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
        entity.Property(item => item.CompanyId).HasColumnName("company_id").IsRequired();
        entity.Property(item => item.InvoiceNumber).HasColumnName("invoice_number").HasMaxLength(30).IsUnicode(false).IsRequired();
        entity.Property(item => item.PeriodStart).HasColumnName("period_start").HasColumnType("date").IsRequired();
        entity.Property(item => item.PeriodEnd).HasColumnName("period_end").HasColumnType("date").IsRequired();
        entity.Property(item => item.Currency).HasColumnName("currency").HasMaxLength(3).IsUnicode(false).HasDefaultValue("JOD");
        entity.Property(item => item.Total).HasColumnName("total").HasPrecision(10, 2).IsRequired();
        entity.Property(item => item.Status).HasColumnName("status").HasMaxLength(10).HasDefaultValue("draft").IsRequired();
        entity.Property(item => item.IssuedAt).HasColumnName("issued_at").HasColumnType("datetime2");
        entity.Property(item => item.DueAt).HasColumnName("due_at").HasColumnType("datetime2");
        entity.Property(item => item.PaidAt).HasColumnName("paid_at").HasColumnType("datetime2");
        entity.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<Company>().WithMany().HasForeignKey(item => item.CompanyId).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(item => item.InvoiceNumber).IsUnique();
        entity.HasIndex(item => new { item.CompanyId, item.PeriodStart });
    }
}
