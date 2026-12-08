using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class PointsLedgerConfiguration : IEntityTypeConfiguration<PointsLedger>
{
    public void Configure(EntityTypeBuilder<PointsLedger> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("points_ledger", table =>
        {
            table.HasCheckConstraint("CK_points_ledger_reason", "reason IN ('earn', 'redeem', 'expire', 'adjust')");
        });
        entity.HasKey(x => x.Id).HasName("PK_points_ledger");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.BookingId).HasColumnName("booking_id").HasColumnType("int");
        entity.Property(x => x.ConsultationId).HasColumnName("consultation_id").HasColumnType("int");
        entity.Property(x => x.OfferId).HasColumnName("offer_id").HasColumnType("int");
        entity.Property(x => x.Points).HasColumnName("points").HasColumnType("int").IsRequired();
        entity.Property(x => x.Reason).HasColumnName("reason").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired();
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_points_ledger_user_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).HasConstraintName("FK_points_ledger_booking_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Consultation>().WithMany().HasForeignKey(x => x.ConsultationId).HasConstraintName("FK_points_ledger_consultation_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Offer>().WithMany().HasForeignKey(x => x.OfferId).HasConstraintName("FK_points_ledger_offer_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("IX_points_user");
        entity.HasIndex(x => new { x.BookingId, x.Reason }).IsUnique().HasFilter("[booking_id] IS NOT NULL");
        entity.HasIndex(x => new { x.ConsultationId, x.Reason }).IsUnique().HasFilter("[consultation_id] IS NOT NULL");
    }
}
