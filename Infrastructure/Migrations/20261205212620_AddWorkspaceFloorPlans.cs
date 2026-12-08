using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaceFloorPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "plan_x",
                table: "units",
                type: "decimal(7,6)",
                precision: 7,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "plan_y",
                table: "units",
                type: "decimal(7,6)",
                precision: 7,
                scale: 6,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "space_floor_plans",
                columns: table => new
                {
                    space_id = table.Column<int>(type: "int", nullable: false),
                    image_id = table.Column<int>(type: "int", nullable: false),
                    width = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    depth = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_space_floor_plans", x => x.space_id);
                    table.CheckConstraint("CK_space_floor_plan_size", "[width] BETWEEN 10 AND 100 AND [depth] BETWEEN 8 AND 100");
                    table.ForeignKey(
                        name: "FK_space_floor_plans_space_images_image_id",
                        column: x => x.image_id,
                        principalTable: "space_images",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_space_floor_plans_spaces_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_units_plan_position",
                table: "units",
                sql: "([plan_x] IS NULL AND [plan_y] IS NULL) OR ([plan_x] IS NOT NULL AND [plan_y] IS NOT NULL AND [plan_x] BETWEEN 0 AND 1 AND [plan_y] BETWEEN 0 AND 1)");

            migrationBuilder.CreateIndex(
                name: "IX_space_floor_plans_image_id",
                table: "space_floor_plans",
                column: "image_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "space_floor_plans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_units_plan_position",
                table: "units");

            migrationBuilder.DropColumn(
                name: "plan_x",
                table: "units");

            migrationBuilder.DropColumn(
                name: "plan_y",
                table: "units");
        }
    }
}
