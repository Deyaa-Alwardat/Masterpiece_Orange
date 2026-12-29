using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.AI;

public class ExpertAvailabilityConfiguration : IEntityTypeConfiguration<ExpertAvailability>
{
    public void Configure(EntityTypeBuilder<ExpertAvailability> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("expert_availability", table =>
        {
            table.HasCheckConstraint("CK_expert_availability_weekday_rule", "weekday BETWEEN 0 AND 6");
            table.HasCheckConstraint("CK_expert_availability_mode", "mode IN ('space', 'online')");
            table.HasCheckConstraint("CK_expert_availability_end_after_start", "end_time > start_time");
        });
        entity.HasKey(x => x.Id).HasName("PK_expert_availability");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.ExpertId).HasColumnName("expert_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.SpaceId).HasColumnName("space_id").HasColumnType("int");
        entity.Property(x => x.SpecificDate).HasColumnName("specific_date").HasColumnType("date");
        entity.Property(x => x.Weekday).HasColumnName("weekday").HasColumnType("tinyint").IsRequired();
        entity.Property(x => x.StartTime).HasColumnName("start_time").HasColumnType("time").IsRequired();
        entity.Property(x => x.EndTime).HasColumnName("end_time").HasColumnType("time").IsRequired();
        entity.Property(x => x.Mode).HasColumnName("mode").HasColumnType("nvarchar(10)").HasMaxLength(10).IsRequired().HasDefaultValue("space");
        entity.HasOne<Expert>().WithMany().HasForeignKey(x => x.ExpertId).HasConstraintName("FK_expert_availability_expert_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Space>().WithMany().HasForeignKey(x => x.SpaceId).HasConstraintName("FK_expert_availability_space_id").OnDelete(DeleteBehavior.NoAction);
    }
}
