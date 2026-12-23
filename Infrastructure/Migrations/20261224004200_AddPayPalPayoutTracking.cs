using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261224004200_AddPayPalPayoutTracking")]
public sealed class AddPayPalPayoutTracking : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<string>("paypal_recipient", "payouts", type: "nvarchar(254)", maxLength: 254, nullable: true);
        m.AddColumn<Guid>("paypal_request_key", "payouts", type: "uniqueidentifier", nullable: true);
        m.AddColumn<decimal>("paypal_amount_usd", "payouts", type: "decimal(12,2)", precision: 12, scale: 2, nullable: true);
        m.AddColumn<string>("paypal_merchant_id", "payouts", type: "nvarchar(64)", maxLength: 64, nullable: true);
        m.AddColumn<string>("paypal_batch_id", "payouts", type: "nvarchar(64)", maxLength: 64, nullable: true);
        m.AddColumn<string>("paypal_item_id", "payouts", type: "nvarchar(64)", maxLength: 64, nullable: true);
        m.AddColumn<string>("paypal_state", "payouts", type: "nvarchar(32)", maxLength: 32, nullable: true);
        m.AddColumn<DateTime>("paypal_approved_at", "payouts", type: "datetime2", nullable: true);
        m.AddColumn<DateTime>("paypal_next_check_at", "payouts", type: "datetime2", nullable: true);
        m.CreateIndex("IX_payouts_paypal_request_key", "payouts", "paypal_request_key", unique: true, filter: "[paypal_request_key] IS NOT NULL");
    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropIndex("IX_payouts_paypal_request_key", "payouts");
        foreach (var column in new[] { "paypal_recipient", "paypal_request_key", "paypal_amount_usd", "paypal_merchant_id", "paypal_batch_id", "paypal_item_id", "paypal_state", "paypal_approved_at", "paypal_next_check_at" })
            m.DropColumn(column, "payouts");
    }
}
