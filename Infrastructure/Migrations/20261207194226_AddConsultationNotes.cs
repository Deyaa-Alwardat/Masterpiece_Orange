using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddConsultationNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "consultation_notes",
                columns: table => new
                {
                    consultation_id = table.Column<int>(type: "int", nullable: false),
                    preparation_json = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    preparation_source = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    raw_notes = table.Column<string>(type: "nvarchar(max)", maxLength: 6000, nullable: false),
                    draft_json = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    draft_model = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    published_json = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    published_revision = table.Column<int>(type: "int", nullable: false),
                    published_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consultation_notes", x => x.consultation_id);
                    table.ForeignKey(
                        name: "FK_consultation_notes_consultations_consultation_id",
                        column: x => x.consultation_id,
                        principalTable: "consultations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "consultation_notes");
        }
    }
}
