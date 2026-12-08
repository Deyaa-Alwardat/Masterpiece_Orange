using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Users;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> entity)
    {
        // Keep this feature's mapping aligned with its reviewed SQL table.
        entity.ToTable("users", table =>
        {
            table.HasCheckConstraint("CK_users_role", "role IN ('user', 'expert', 'owner', 'company', 'admin')");
            table.HasCheckConstraint("CK_users_status", "status IN ('active', 'pending', 'suspended')");
        });
        entity.HasKey(x => x.Id).HasName("PK_users");
        entity.Property(x => x.Id).HasColumnName("id").HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
        entity.Property(x => x.CompanyId).HasColumnName("company_id").HasColumnType("int");
        entity.Property(x => x.Name).HasColumnName("name").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
        entity.Property(x => x.Email).HasColumnName("email").HasColumnType("nvarchar(150)").HasMaxLength(150).IsRequired();
        entity.Property(x => x.PasswordHash).HasColumnName("password_hash").HasColumnType("varchar(255)").HasMaxLength(255).IsUnicode(false).IsRequired();
        entity.Property(x => x.SecurityStamp).HasColumnName("security_stamp").HasColumnType("varchar(32)").HasMaxLength(32).IsUnicode(false).IsRequired().HasDefaultValueSql("LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''))");
        entity.Property(x => x.Role).HasColumnName("role").HasColumnType("nvarchar(20)").HasMaxLength(20).IsRequired().HasDefaultValue("user");
        entity.Property(x => x.Phone).HasColumnName("phone").HasColumnType("nvarchar(30)").HasMaxLength(30);
        entity.Property(x => x.City).HasColumnName("city").HasColumnType("nvarchar(60)").HasMaxLength(60);
        entity.Property(x => x.Bio).HasColumnName("bio").HasColumnType("nvarchar(500)").HasMaxLength(500);
        entity.Property(x => x.AvatarImage).HasColumnName("avatar_image").HasColumnType("varbinary(max)");
        entity.Property(x => x.RowVersion).HasColumnName("row_version").IsRowVersion();
        entity.Property(x => x.Status).HasColumnName("status").HasColumnType("nvarchar(20)").HasMaxLength(20).IsRequired().HasDefaultValue("active");
        entity.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasIndex(x => x.Email).IsUnique().HasDatabaseName("UQ_users_email");
        entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).HasConstraintName("FK_users_company_id").OnDelete(DeleteBehavior.NoAction);
    }
}
