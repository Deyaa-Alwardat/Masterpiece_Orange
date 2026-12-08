using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Users;

public class CompanyMemberConfiguration : IEntityTypeConfiguration<CompanyMember>
{
    public void Configure(EntityTypeBuilder<CompanyMember> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("company_members", table =>
        {
        });
        entity.HasKey(x => x.Id).HasName("PK_company_members");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.CompanyId).HasColumnName("company_id").HasColumnType("int").IsRequired();
        entity.Property(x => x.UserId).HasColumnName("user_id").HasColumnType("int");
        entity.Property(x => x.Name).HasColumnName("name").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
        entity.Property(x => x.Email).HasColumnName("email").HasColumnType("varchar(150)").HasMaxLength(150).IsUnicode(false).IsRequired();
        entity.Property(x => x.JobTitle).HasColumnName("job_title").HasColumnType("nvarchar(80)").HasMaxLength(80);
        entity.Property(x => x.IsAdmin).HasColumnName("is_admin").HasColumnType("bit").IsRequired().HasDefaultValue(false);
        entity.HasIndex(x => new { x.CompanyId, x.Email }).IsUnique().HasDatabaseName("UQ_company_members_company_id_email");
        entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).HasConstraintName("FK_company_members_company_id").OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_company_members_user_id").OnDelete(DeleteBehavior.NoAction);
    }
}
