using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class BookingUnitConfiguration : IEntityTypeConfiguration<BookingUnit>
{
    public void Configure(EntityTypeBuilder<BookingUnit> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("booking_units", table =>
        {
        });
        entity.HasKey(x => new { x.BookingId, x.UnitId }).HasName("PK_booking_units");
        entity.Property(x => x.BookingId).HasColumnName("booking_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.UnitId).HasColumnName("unit_id").HasColumnType("int").IsRequired();
        entity.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).HasConstraintName("FK_booking_units_booking_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Unit>().WithMany().HasForeignKey(x => x.UnitId).HasConstraintName("FK_booking_units_unit_id").OnDelete(DeleteBehavior.NoAction);
    }
}
