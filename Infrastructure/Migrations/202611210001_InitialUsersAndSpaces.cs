using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("202611210001_InitialUsersAndSpaces")]
public partial class InitialUsersAndSpaces : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Create the first working Code First slice in dependency order.
        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                password_hash = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: false),
                role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "user"),
                status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "active"),
                phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                city = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                bio = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_users", x => x.id);
                table.CheckConstraint("CK_users_role", "[role] IN ('user', 'expert', 'owner', 'company', 'admin')");
                table.CheckConstraint("CK_users_status", "[status] IN ('active', 'pending', 'suspended')");
            });

        migrationBuilder.CreateTable(
            name: "spaces",
            columns: table => new
            {
                id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                owner_id = table.Column<int>(type: "int", nullable: false),
                name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                area = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                city = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                daily_price = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                hourly_price = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                address = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                opening_hours = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                instant_approval = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                rating_avg = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_spaces", x => x.id);
                table.CheckConstraint("CK_spaces_daily_price_rule", "[daily_price] >= 0");
                table.CheckConstraint("CK_spaces_hourly_price_rule", "[hourly_price] >= 0");
                table.CheckConstraint("CK_spaces_status", "[status] IN ('pending', 'active', 'paused', 'rejected')");
                table.ForeignKey("FK_spaces_owner_id", x => x.owner_id, "users", "id");
            });

        migrationBuilder.CreateIndex("UQ_users_email", "users", "email", unique: true);
        migrationBuilder.CreateIndex("IX_spaces_owner_id", "spaces", "owner_id");
        migrationBuilder.CreateIndex("IX_spaces_status", "spaces", "status");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Drop dependent tables before their parent table.
        migrationBuilder.DropTable(name: "spaces");
        migrationBuilder.DropTable(name: "users");
    }
}
