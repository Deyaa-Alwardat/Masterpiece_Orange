using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261225160000_AddJoPaccTransactions")]
public sealed class AddJoPaccTransactions : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable(
            name: "jopacc_transactions",
            columns: t => new
            {
                id = t.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                request_id = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
                transaction_reference = t.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                user_id = t.Column<int>(type: "int", nullable: false),
                company_id = t.Column<int>(type: "int", nullable: true),
                booking_id = t.Column<int>(type: "int", nullable: true),
                consultation_id = t.Column<int>(type: "int", nullable: true),
                invoice_id = t.Column<int>(type: "int", nullable: true),
                subscription_plan_code = t.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                amount = t.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                currency = t.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                status = t.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                mode = t.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                debtor_alias = t.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                creditor_iban = t.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                purpose_code = t.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                message_id = t.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                confirmation_id = t.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                error_code = t.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                error_message = t.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                wallet_transaction_id = t.Column<int>(type: "int", nullable: true),
                created_at = t.Column<DateTime>(type: "datetime2", nullable: false),
                expires_at = t.Column<DateTime>(type: "datetime2", nullable: false),
                confirmed_at = t.Column<DateTime>(type: "datetime2", nullable: true),
                row_version = t.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: t =>
            {
                t.PrimaryKey("PK_jopacc_transactions", x => x.id);
                t.CheckConstraint("CK_jopacc_amount", "[amount] BETWEEN 1 AND 2000");
                t.CheckConstraint("CK_jopacc_currency", "[currency] = 'JOD'");
                t.CheckConstraint("CK_jopacc_status", "[status] IN ('pending','succeeded','failed','cancelled','expired')");
                t.CheckConstraint("CK_jopacc_target", "([booking_id] IS NULL OR [consultation_id] IS NULL)");
                t.ForeignKey("FK_jopacc_transactions_users_user_id", x => x.user_id, "users", "id");
                t.ForeignKey("FK_jopacc_transactions_companies_company_id", x => x.company_id, "companies", "id");
                t.ForeignKey("FK_jopacc_transactions_bookings_booking_id", x => x.booking_id, "bookings", "id");
                t.ForeignKey("FK_jopacc_transactions_consultations_consultation_id", x => x.consultation_id, "consultations", "id");
                t.ForeignKey("FK_jopacc_transactions_company_invoices_invoice_id", x => x.invoice_id, "company_invoices", "id");
                t.ForeignKey("FK_jopacc_transactions_wallet_transactions_wallet_transaction_id", x => x.wallet_transaction_id, "wallet_transactions", "id");
            });

        // Match the FK indexes in the EF model snapshot.
        m.CreateIndex("IX_jopacc_transactions_booking_id", "jopacc_transactions", "booking_id");
        m.CreateIndex("IX_jopacc_transactions_company_id", "jopacc_transactions", "company_id");
        m.CreateIndex("IX_jopacc_transactions_consultation_id", "jopacc_transactions", "consultation_id");
        m.CreateIndex("IX_jopacc_transactions_invoice_id", "jopacc_transactions", "invoice_id");
        m.CreateIndex("IX_jopacc_transactions_wallet_transaction_id", "jopacc_transactions", "wallet_transaction_id");
        m.CreateIndex("UQ_jopacc_transactions_user_request", "jopacc_transactions", ["user_id", "request_id"], unique: true);
        m.CreateIndex("UQ_jopacc_transactions_reference", "jopacc_transactions", "transaction_reference", unique: true);
        m.CreateIndex("IX_jopacc_transactions_status_created", "jopacc_transactions", ["status", "created_at"]);
    }

    protected override void Down(MigrationBuilder m) => m.DropTable("jopacc_transactions");
}
