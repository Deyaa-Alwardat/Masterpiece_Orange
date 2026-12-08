using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.AI;

public class ExpertSkillConfiguration : IEntityTypeConfiguration<ExpertSkill>
{
    public void Configure(EntityTypeBuilder<ExpertSkill> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("expert_skills", table =>
        {
        });
        entity.HasKey(x => new { x.ExpertId, x.SkillId }).HasName("PK_expert_skills");
        entity.Property(x => x.ExpertId).HasColumnName("expert_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.SkillId).HasColumnName("skill_id").HasColumnType("int").IsRequired();
        entity.HasOne<Expert>().WithMany().HasForeignKey(x => x.ExpertId).HasConstraintName("FK_expert_skills_expert_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Skill>().WithMany().HasForeignKey(x => x.SkillId).HasConstraintName("FK_expert_skills_skill_id").OnDelete(DeleteBehavior.Cascade);
    }
}
