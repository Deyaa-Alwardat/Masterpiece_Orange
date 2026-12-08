using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.AI;

public class ExpertConfiguration : IEntityTypeConfiguration<Expert>
{
    public void Configure(EntityTypeBuilder<Expert> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("experts", table =>
        {
            table.HasCheckConstraint("CK_experts_hourly_rate_rule", "hourly_rate >= 0");
            table.HasCheckConstraint("CK_experts_status", "status IN ('pending', 'approved', 'suspended')");
        });
        entity.HasKey(x => x.Id).HasName("PK_experts");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.HomeSpaceId).HasColumnName("home_space_id").HasColumnType("int");
        entity.Property(x => x.Title).HasColumnName("title").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
        entity.Property(x => x.Bio).HasColumnName("bio").HasColumnType("nvarchar(1000)").HasMaxLength(1000);
        entity.Property(x => x.HourlyRate).HasColumnName("hourly_rate").HasColumnType("decimal(8,2)").HasPrecision(8, 2).IsRequired();
        entity.Property(x => x.RatingAvg).HasColumnName("rating_avg").HasColumnType("decimal(3,2)").HasPrecision(3, 2);
        entity.Property(x => x.SessionsCount).HasColumnName("sessions_count").HasColumnType("int").IsRequired().HasDefaultValue(0);
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(20)").HasMaxLength(20).IsRequired().HasDefaultValue("pending");
        entity.HasIndex(x => x.UserId).IsUnique().HasDatabaseName("UQ_experts_user_id");
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_experts_user_id").OnDelete(DeleteBehavior.NoAction);
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.HomeSpaceId).HasConstraintName("FK_experts_home_space_id").OnDelete(DeleteBehavior.NoAction);
    }
}
