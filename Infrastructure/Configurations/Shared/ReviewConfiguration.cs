using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Shared;

public class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("reviews", table =>
        {
            table.HasCheckConstraint("CK_reviews_rating_rule", "rating BETWEEN 1 AND 5");
            table.HasCheckConstraint("CK_reviews_one_target", "(booking_id IS NULL AND consultation_id IS NOT NULL) OR (booking_id IS NOT NULL AND consultation_id IS NULL)");
        });
        entity.HasKey(x => x.Id).HasName("PK_reviews");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.AuthorId).HasColumnName("author_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.BookingId).HasColumnName("booking_id").HasColumnType("int");
        entity.Property(x => x.ConsultationId).HasColumnName("consultation_id").HasColumnType("int");
        entity.Property(x => x.Rating).HasColumnName("rating").HasColumnType("tinyint").IsRequired();
        entity.Property(x => x.Tags).HasColumnName("tags").HasColumnType("nvarchar(200)").HasMaxLength(200);
        entity.Property(x => x.Comment).HasColumnName("comment").HasColumnType("nvarchar(1000)").HasMaxLength(1000);
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.AuthorId).HasConstraintName("FK_reviews_author_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).HasConstraintName("FK_reviews_booking_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Consultation>().WithMany().HasForeignKey(x => x.ConsultationId).HasConstraintName("FK_reviews_consultation_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasIndex(x => x.BookingId).IsUnique().HasFilter("[booking_id] IS NOT NULL").HasDatabaseName("UQ_reviews_booking_id");
        entity.HasIndex(x => x.ConsultationId).IsUnique().HasFilter("[consultation_id] IS NOT NULL").HasDatabaseName("UQ_reviews_consultation_id");
    }
}
