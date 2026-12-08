using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Spaces;

public class ServiceRequestConfiguration : IEntityTypeConfiguration<ServiceRequest>
{
    public void Configure(EntityTypeBuilder<ServiceRequest> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("service_requests", table =>
        {
            table.HasCheckConstraint("CK_service_requests_status", "status IN ('open', 'progress', 'done')");
        });
        entity.HasKey(x => x.Id).HasName("PK_service_requests");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.BookingId).HasColumnName("booking_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.UnitId).HasColumnName("unit_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.ServiceId).HasColumnName("service_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.Note).HasColumnName("note").HasColumnType("nvarchar(300)").HasMaxLength(300);
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("open");
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).HasConstraintName("FK_service_requests_booking_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Unit>().WithMany().HasForeignKey(x => x.UnitId).HasConstraintName("FK_service_requests_unit_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId).HasConstraintName("FK_service_requests_service_id").OnDelete(DeleteBehavior.NoAction);
    }
}
