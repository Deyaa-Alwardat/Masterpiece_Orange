using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public class BookingServiceConfiguration : IEntityTypeConfiguration<BookingService>
{
    public void Configure(EntityTypeBuilder<BookingService> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("booking_services", table =>
        {
        });
        entity.HasKey(x => new { x.BookingId, x.ServiceId }).HasName("PK_booking_services");
        entity.Property(x => x.BookingId).HasColumnName("booking_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.ServiceId).HasColumnName("service_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Price).HasColumnName("price").HasColumnType("decimal(6,2)").HasPrecision(6, 2).IsRequired().HasDefaultValue(0);
        entity.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).HasConstraintName("FK_booking_services_booking_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId).HasConstraintName("FK_booking_services_service_id").OnDelete(DeleteBehavior.NoAction);
    }
}
