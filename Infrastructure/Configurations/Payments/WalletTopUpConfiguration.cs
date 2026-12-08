using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class WalletTopUpConfiguration : IEntityTypeConfiguration<WalletTopUp>
{
    public void Configure(EntityTypeBuilder<WalletTopUp> entity)
    {
        // A requested transfer does not change the balance until an admin verifies it.
        entity.ToTable("wallet_top_ups", table =>
        {
            table.HasCheckConstraint("CK_wallet_top_ups_amount", "[amount] > 0");
            table.HasCheckConstraint("CK_wallet_top_ups_method", "[method] = 'transfer'");
            table.HasCheckConstraint("CK_wallet_top_ups_status", "[status] IN ('requested', 'approved', 'rejected')");
        });
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
        entity.Property(item => item.UserId).HasColumnName("user_id").IsRequired();
        entity.Property(item => item.Amount).HasColumnName("amount").HasPrecision(10, 2).IsRequired();
        entity.Property(item => item.Method).HasColumnName("method").HasMaxLength(10).HasDefaultValue("transfer").IsRequired();
        entity.Property(item => item.Reference).HasColumnName("reference").HasMaxLength(100).IsUnicode(false).IsRequired();
        entity.Property(item => item.Status).HasColumnName("status").HasMaxLength(10).HasDefaultValue("requested").IsRequired();
        entity.Property(item => item.ResolvedBy).HasColumnName("resolved_by");
        entity.Property(item => item.RequestedAt).HasColumnName("requested_at").HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(item => item.ResolvedAt).HasColumnName("resolved_at").HasColumnType("datetime2");
        entity.HasOne<User>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<User>().WithMany().HasForeignKey(item => item.ResolvedBy).OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(item => item.Reference).IsUnique();
        entity.HasIndex(item => new { item.UserId, item.RequestedAt });
        entity.HasIndex(item => item.Status);
    }
}
