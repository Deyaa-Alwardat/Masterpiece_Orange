using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
{
    public void Configure(EntityTypeBuilder<WalletTransaction> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("wallet_transactions", table =>
        {
            table.HasCheckConstraint("CK_wallet_transactions_type", "type IN ('topup', 'booking', 'consultation', 'refund', 'payout', 'adjustment')");
            table.HasCheckConstraint("CK_wallet_transactions_method", "method IN ('wallet', 'transfer', 'card')");
        });
        entity.HasKey(x => x.Id).HasName("PK_wallet_transactions");
        entity.HasKey(x => x.Id).IsClustered(false);
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.BookingId).HasColumnName("booking_id").HasColumnType("int");
        entity.Property(x => x.ConsultationId).HasColumnName("consultation_id").HasColumnType("int");
        entity.Property(x => x.WalletTopUpId).HasColumnName("wallet_top_up_id").HasColumnType("int");
        entity.Property(x => x.Type).HasColumnName("type").HasColumnType("nvarchar(15)").HasMaxLength(15).IsRequired();
        entity.Property(x => x.Amount).HasColumnName("amount").HasColumnType("decimal(10,2)").HasPrecision(10, 2).IsRequired();
        entity.Property(x => x.Method).HasColumnName("method").HasColumnType("nvarchar(10)").HasMaxLength(10);
        entity.Property(x => x.Description).HasColumnName("description").HasColumnType("nvarchar(200)").HasMaxLength(200);
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_wallet_transactions_user_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).HasConstraintName("FK_wallet_transactions_booking_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Consultation>().WithMany().HasForeignKey(x => x.ConsultationId).HasConstraintName("FK_wallet_transactions_consultation_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<WalletTopUp>().WithMany().HasForeignKey(x => x.WalletTopUpId).HasConstraintName("FK_wallet_transactions_wallet_top_up_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(x => x.WalletTopUpId).IsUnique().HasFilter("[wallet_top_up_id] IS NOT NULL");
        entity.HasIndex(x => new { x.UserId, x.CreatedAt }).IsClustered().HasDatabaseName("CIX_wallet_transactions");
    }
}
