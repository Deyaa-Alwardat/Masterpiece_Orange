using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class SubscriptionPlanConfiguration : IEntityTypeConfiguration<SubscriptionPlan>
{
    public void Configure(EntityTypeBuilder<SubscriptionPlan> entity)
    {
        // Plans are data-managed, so new tiers do not need a code change.
        entity.ToTable("subscription_plans", table =>
            table.HasCheckConstraint("CK_subscription_plans_price", "[price] >= 0"));
        entity.HasKey(item => item.Code);
        entity.Property(item => item.Code).HasColumnName("code").HasMaxLength(30).IsUnicode(false);
        entity.Property(item => item.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
        entity.Property(item => item.Price).HasColumnName("price").HasPrecision(10, 2).IsRequired();
        entity.Property(item => item.Currency).HasColumnName("currency").HasMaxLength(3).IsUnicode(false).HasDefaultValue("JOD");
        entity.Property(item => item.BillingInterval).HasColumnName("billing_interval").HasMaxLength(10).HasDefaultValue("month");
        entity.Property(item => item.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        entity.Property(item => item.FeaturesJson).HasColumnName("features_json").HasColumnType("nvarchar(max)");
        entity.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
    }
}
