using System;
using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;
public partial class AddPayoutRequestSafety : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(name: "client_request_id", table: "payouts", type: "uniqueidentifier", nullable: true);
        migrationBuilder.CreateIndex(name: "UX_payouts_user_request", table: "payouts", columns: new[] { "user_id", "client_request_id" }, unique: true, filter: "[client_request_id] IS NOT NULL");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "UX_payouts_user_request", table: "payouts");
        migrationBuilder.DropColumn(name: "client_request_id", table: "payouts");
    }
}
