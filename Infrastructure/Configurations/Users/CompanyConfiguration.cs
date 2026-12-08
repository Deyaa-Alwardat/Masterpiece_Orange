using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Users;

public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("companies", table =>
        {
            table.HasCheckConstraint("CK_companies_monthly_budget_rule", "monthly_budget >= 0");
            table.HasCheckConstraint("CK_companies_status", "status IN ('pending', 'approved', 'suspended')");
        });
        entity.HasKey(x => x.Id).HasName("PK_companies");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.Name).HasColumnName("name").HasColumnType("nvarchar(120)").HasMaxLength(120).IsRequired();
        entity.Property(x => x.ContactEmail).HasColumnName("contact_email").HasColumnType("varchar(150)").HasMaxLength(150).IsUnicode(false);
        entity.Property(x => x.Industry).HasColumnName("industry").HasColumnType("nvarchar(60)").HasMaxLength(60);
        entity.Property(x => x.SizeRange).HasColumnName("size_range").HasColumnType("nvarchar(20)").HasMaxLength(20);
        entity.Property(x => x.City).HasColumnName("city").HasColumnType("nvarchar(60)").HasMaxLength(60);
        entity.Property(x => x.TaxId).HasColumnName("tax_id").HasColumnType("varchar(30)").HasMaxLength(30).IsUnicode(false);
        entity.Property(x => x.Website).HasColumnName("website").HasColumnType("varchar(150)").HasMaxLength(150).IsUnicode(false);
        entity.Property(x => x.MonthlyBudget).HasColumnName("monthly_budget").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(20)").HasMaxLength(20).IsRequired().HasDefaultValue("pending");
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasIndex(x => x.TaxId).IsUnique().HasFilter("[tax_id] IS NOT NULL").HasDatabaseName("UQ_companies_tax_id");
    }
}
 
