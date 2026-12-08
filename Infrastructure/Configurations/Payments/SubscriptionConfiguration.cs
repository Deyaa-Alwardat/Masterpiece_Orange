using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> entity)
    {
        // A subscription belongs to either one member or one company.
        entity.ToTable("subscriptions", table =>
        {
            table.HasCheckConstraint("CK_subscriptions_one_owner", "([user_id] IS NULL AND [company_id] IS NOT NULL) OR ([user_id] IS NOT NULL AND [company_id] IS NULL)");
            table.HasCheckConstraint("CK_subscriptions_status", "[status] IN ('pending', 'trial', 'active', 'past_due', 'cancelled', 'expired')");
            table.HasCheckConstraint("CK_subscriptions_period", "[period_end] > [period_start]");
        });
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
        entity.Property(item => item.UserId).HasColumnName("user_id");
        entity.Property(item => item.CompanyId).HasColumnName("company_id");
        entity.Property(item => item.PlanCode).HasColumnName("plan_code").HasMaxLength(30).IsUnicode(false).IsRequired();
        entity.Property(item => item.Status).HasColumnName("status").HasMaxLength(12).HasDefaultValue("pending").IsRequired();
        entity.Property(item => item.Provider).HasColumnName("provider").HasMaxLength(30).IsUnicode(false).IsRequired();
        entity.Property(item => item.ExternalSubscriptionId).HasColumnName("external_subscription_id").HasMaxLength(100).IsUnicode(false);
        entity.Property(item => item.StartedAt).HasColumnName("started_at").HasColumnType("datetime2").IsRequired();
        entity.Property(item => item.PeriodStart).HasColumnName("period_start").HasColumnType("datetime2").IsRequired();
        entity.Property(item => item.PeriodEnd).HasColumnName("period_end").HasColumnType("datetime2").IsRequired();
        entity.Property(item => item.CancelAtPeriodEnd).HasColumnName("cancel_at_period_end").HasDefaultValue(false);
        entity.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(item => item.UpdatedAt).HasColumnName("updated_at").HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Company>().WithMany().HasForeignKey(item => item.CompanyId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(item => item.PlanCode).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(item => new { item.UserId, item.Status });
        entity.HasIndex(item => new { item.CompanyId, item.Status });
        entity.HasIndex(item => new { item.Provider, item.ExternalSubscriptionId })
            .IsUnique().HasFilter("[external_subscription_id] IS NOT NULL");
    }
}
