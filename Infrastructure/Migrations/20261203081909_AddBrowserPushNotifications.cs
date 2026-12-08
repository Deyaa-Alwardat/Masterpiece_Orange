using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBrowserPushNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "browser_push_devices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    endpoint_hash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    protected_subscription = table.Column<string>(type: "nvarchar(max)", maxLength: 6000, nullable: false),
                    security_stamp = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    locale = table.Column<string>(type: "varchar(2)", unicode: false, maxLength: 2, nullable: false),
                    enabled = table.Column<bool>(type: "bit", nullable: false),
                    first_notification_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_browser_push_devices", x => x.id);
                    table.ForeignKey(
                        name: "FK_browser_push_devices_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "browser_push_deliveries",
                columns: table => new
                {
                    device_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    notification_id = table.Column<int>(type: "int", nullable: false),
                    attempts = table.Column<int>(type: "int", nullable: false),
                    retry_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    completed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    status_code = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_browser_push_deliveries", x => new { x.device_id, x.notification_id });
                    table.ForeignKey(
                        name: "FK_browser_push_deliveries_browser_push_devices_device_id",
                        column: x => x.device_id,
                        principalTable: "browser_push_devices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_browser_push_deliveries_notifications_notification_id",
                        column: x => x.notification_id,
                        principalTable: "notifications",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_browser_push_deliveries_notification_id",
                table: "browser_push_deliveries",
                column: "notification_id");

            migrationBuilder.CreateIndex(
                name: "IX_browser_push_devices_endpoint_hash",
                table: "browser_push_devices",
                column: "endpoint_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_browser_push_devices_user_id_enabled",
                table: "browser_push_devices",
                columns: new[] { "user_id", "enabled" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "browser_push_deliveries");

            migrationBuilder.DropTable(
                name: "browser_push_devices");
        }
    }
}
