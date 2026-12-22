using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261221192900_AddCompanyPayPalInvoice")]
public sealed class AddCompanyPayPalInvoice : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("CompanyInvoiceId", "paypal_payments", "int", nullable: true);
        migrationBuilder.CreateIndex("IX_paypal_payments_CompanyInvoiceId", "paypal_payments", "CompanyInvoiceId");
        migrationBuilder.AddForeignKey("FK_paypal_payments_company_invoices_CompanyInvoiceId", "paypal_payments", "CompanyInvoiceId", "company_invoices", principalColumn: "id", onDelete: ReferentialAction.NoAction);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_paypal_payments_company_invoices_CompanyInvoiceId", "paypal_payments");
        migrationBuilder.DropIndex("IX_paypal_payments_CompanyInvoiceId", "paypal_payments");
        migrationBuilder.DropColumn("CompanyInvoiceId", "paypal_payments");
    }
}
