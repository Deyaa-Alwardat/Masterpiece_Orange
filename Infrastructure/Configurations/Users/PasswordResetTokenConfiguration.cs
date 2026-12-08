using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Users;

public sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> entity)
    {
        entity.ToTable("password_reset_tokens", table =>
        {
            table.HasCheckConstraint("CK_password_reset_tokens_expiry", "expires_at > created_at");
        });
        entity.HasKey(item => item.Id).HasName("PK_password_reset_tokens");
        entity.Property(item => item.Id).HasColumnName("id").HasColumnType("int").ValueGeneratedOnAdd();
        entity.Property(item => item.UserId).HasColumnName("user_id").HasColumnType("int").IsRequired();
        entity.Property(item => item.TokenHash).HasColumnName("token_hash").HasColumnType("char(64)").HasMaxLength(64).IsUnicode(false).IsRequired();
        entity.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("datetime2").IsRequired();
        entity.Property(item => item.ExpiresAt).HasColumnName("expires_at").HasColumnType("datetime2").IsRequired();
        entity.Property(item => item.UsedAt).HasColumnName("used_at").HasColumnType("datetime2");
        entity.HasIndex(item => item.TokenHash).IsUnique().HasDatabaseName("UQ_password_reset_tokens_hash");
        entity.HasIndex(item => new { item.UserId, item.CreatedAt }).HasDatabaseName("IX_password_reset_tokens_user_created");
        entity.HasOne<User>().WithMany().HasForeignKey(item => item.UserId).HasConstraintName("FK_password_reset_tokens_users").OnDelete(DeleteBehavior.Cascade);
    }
}
