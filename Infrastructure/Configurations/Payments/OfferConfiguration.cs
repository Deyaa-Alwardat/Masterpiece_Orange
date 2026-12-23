using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class OfferConfiguration : IEntityTypeConfiguration<Offer>
{
    public void Configure(EntityTypeBuilder<Offer> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("offers", table =>
        {
            table.HasCheckConstraint("CK_offers_recipient", "recipient_role IN ('user', 'company', 'both')");
            table.HasCheckConstraint("CK_offers_audience", "audience IN ('public', 'member', 'reward')");
            table.HasCheckConstraint("CK_offers_discount_type", "discount_type IN ('percent', 'fixed')");
            table.HasCheckConstraint("CK_offers_discount_value_rule", "discount_value > 0");
            table.HasCheckConstraint("CK_offers_applies_to", "applies_to IN ('space', 'consultation', 'any')");
            table.HasCheckConstraint("CK_offers_provider_type", "provider_type IN ('nexus', 'owner')");
        });
        entity.HasKey(x => x.Id).HasName("PK_offers");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int");
        entity.Property(x => x.ExpertId).HasColumnName("expert_id").HasColumnType("int");
        entity.Property(x => x.Code).HasColumnName("code").HasColumnType("varchar(30)").HasMaxLength(30).IsUnicode(false);
        entity.Property(x => x.Title).HasColumnName("title").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
        entity.Property(x => x.Description).HasColumnName("description").HasColumnType("nvarchar(300)").HasMaxLength(300);
        entity.Property(x => x.RecipientRole).HasColumnName("recipient_role").HasMaxLength(10).HasDefaultValue("user").IsRequired();
        entity.Property(x => x.CreatedByProviderUserId).HasColumnName("created_by_provider_user_id");
        entity.Property(x => x.Audience).HasColumnName("audience").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("public");
        entity.Property(x => x.DiscountType).HasColumnName("discount_type").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired();
        entity.Property(x => x.DiscountValue).HasColumnName("discount_value").HasColumnType("decimal(8,2)").HasPrecision(8, 2).IsRequired();
        entity.Property(x => x.MaxDiscount).HasColumnName("max_discount").HasColumnType("decimal(8,2)").HasPrecision(8, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.MinSpend).HasColumnName("min_spend").HasColumnType("decimal(8,2)").HasPrecision(8, 2).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.AppliesTo).HasColumnName("applies_to").HasColumnType("nvarchar(15)").HasMaxLength(15).IsRequired().HasDefaultValue("any");
        entity.Property(x => x.ProviderType).HasColumnName("provider_type").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("nexus");
        entity.Property(x => x.PointsCost).HasColumnName("points_cost").HasColumnType("int");
        entity.Property(x => x.PerUserLimit).HasColumnName("per_user_limit").HasColumnType("int").IsRequired().HasDefaultValue(1);
        entity.Property(x => x.TotalLimit).HasColumnName("total_limit").HasColumnType("int").IsRequired().HasDefaultValue(0);
        entity.Property(x => x.MinCompletedBookings).HasColumnName("min_completed_bookings").HasColumnType("int").IsRequired().HasDefaultValue(0);
        entity.Property(x => x.IsActive).HasColumnName("is_active").HasColumnType("bit").IsRequired().HasDefaultValue(true);
        entity.Property(x => x.ExpiresAt).HasColumnName("expires_at").HasColumnType("date");
        entity.HasIndex(x => x.Code).IsUnique().HasFilter("[code] IS NOT NULL").HasDatabaseName("UQ_offers_code");
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_offers_space_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Expert>().WithMany().HasForeignKey(x => x.ExpertId).HasConstraintName("FK_offers_expert_id").OnDelete(DeleteBehavior.NoAction);
    }
}
