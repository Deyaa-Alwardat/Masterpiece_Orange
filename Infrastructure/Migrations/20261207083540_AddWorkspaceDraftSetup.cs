using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaceDraftSetup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_spaces_status",
                table: "spaces");

            migrationBuilder.DropCheckConstraint(
                name: "CK_approval_requests_status",
                table: "approval_requests");

            migrationBuilder.AddCheckConstraint(
                name: "CK_spaces_status",
                table: "spaces",
                sql: "status IN ('draft', 'pending', 'active', 'paused', 'rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_approval_requests_status",
                table: "approval_requests",
                sql: "status IN ('pending', 'approved', 'rejected', 'withdrawn')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_spaces_status",
                table: "spaces");

            migrationBuilder.DropCheckConstraint(
                name: "CK_approval_requests_status",
                table: "approval_requests");

            migrationBuilder.AddCheckConstraint(
                name: "CK_spaces_status",
                table: "spaces",
                sql: "status IN ('pending', 'active', 'paused', 'rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_approval_requests_status",
                table: "approval_requests",
                sql: "status IN ('pending', 'approved', 'rejected')");
        }
    }
}
