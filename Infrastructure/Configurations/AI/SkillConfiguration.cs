using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.AI;

public class SkillConfiguration : IEntityTypeConfiguration<Skill>
{
    public void Configure(EntityTypeBuilder<Skill> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("skills", table =>
        {
        });
        entity.HasKey(x => x.Id).HasName("PK_skills");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.Name).HasColumnName("name").HasColumnType("nvarchar(60)").HasMaxLength(60).IsRequired();
        entity.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UQ_skills_name");
    }
}
