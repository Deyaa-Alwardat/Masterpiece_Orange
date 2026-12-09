using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaceReviewDeadlines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_bookings_cancel_reason",
                table: "bookings");

            migrationBuilder.AddColumn<DateTime>(
                name: "review_by",
                table: "bookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "review_reminder_sent_at",
                table: "bookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_bookings_review_by",
                table: "bookings",
                column: "review_by",
                filter: "[status] = 'pending'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_bookings_cancel_reason",
                table: "bookings",
                sql: "cancel_reason IS NULL OR cancel_reason IN ('late', 'noshow', 'timeout')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_bookings_review_by",
                table: "bookings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_bookings_cancel_reason",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "review_by",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "review_reminder_sent_at",
                table: "bookings");

            migrationBuilder.AddCheckConstraint(
                name: "CK_bookings_cancel_reason",
                table: "bookings",
                sql: "cancel_reason IS NULL OR cancel_reason IN ('late', 'noshow')");
        }
    }
}
