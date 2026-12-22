using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

public partial class AddVerificationDocumentTypes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "document_type",
            table: "approval_documents",
            type: "nvarchar(60)",
            maxLength: 60,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "document_type", table: "approval_documents");
    }
}
