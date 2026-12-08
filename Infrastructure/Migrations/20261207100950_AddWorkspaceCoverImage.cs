using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaceCoverImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_cover",
                table: "space_images",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Preserve existing galleries: their first real photo becomes the initial cover.
            migrationBuilder.Sql("""
                UPDATE image SET is_cover = 1
                FROM dbo.space_images AS image
                JOIN (SELECT space_id, MIN(id) AS cover_id FROM dbo.space_images WHERE kind = 'photo' GROUP BY space_id) AS chosen
                  ON image.id = chosen.cover_id;
                """);
            migrationBuilder.CreateIndex(
                name: "UX_space_images_cover",
                table: "space_images",
                column: "space_id",
                unique: true,
                filter: "[is_cover] = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_space_images_cover",
                table: "space_images",
                sql: "is_cover = 0 OR kind = 'photo'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_space_images_cover",
                table: "space_images");

            migrationBuilder.DropCheckConstraint(
                name: "CK_space_images_cover",
                table: "space_images");

            migrationBuilder.DropColumn(
                name: "is_cover",
                table: "space_images");
        }
    }
}
