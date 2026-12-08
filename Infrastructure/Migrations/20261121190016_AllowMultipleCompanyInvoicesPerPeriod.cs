using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AllowMultipleCompanyInvoicesPerPeriod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_company_invoices_company_id_period_start",
                table: "company_invoices");

            migrationBuilder.CreateIndex(
                name: "IX_company_invoices_company_id_period_start",
                table: "company_invoices",
                columns: new[] { "company_id", "period_start" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_company_invoices_company_id_period_start",
                table: "company_invoices");

            migrationBuilder.CreateIndex(
                name: "IX_company_invoices_company_id_period_start",
                table: "company_invoices",
                columns: new[] { "company_id", "period_start" },
                unique: true);
        }
    }
}
