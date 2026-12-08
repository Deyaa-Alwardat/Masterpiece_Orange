using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOfferExpertTarget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "expert_id",
                table: "offers",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_offers_expert_id",
                table: "offers",
                column: "expert_id");

            migrationBuilder.AddForeignKey(
                name: "FK_offers_expert_id",
                table: "offers",
                column: "expert_id",
                principalTable: "experts",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_offers_expert_id",
                table: "offers");

            migrationBuilder.DropIndex(
                name: "IX_offers_expert_id",
                table: "offers");

            migrationBuilder.DropColumn(
                name: "expert_id",
                table: "offers");
        }
    }
}
