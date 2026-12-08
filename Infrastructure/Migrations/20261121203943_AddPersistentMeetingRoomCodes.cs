using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPersistentMeetingRoomCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "room_code",
                table: "meetings",
                type: "varchar(50)",
                unicode: false,
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "meeting_room_code",
                table: "consultations",
                type: "varchar(50)",
                unicode: false,
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UQ_meetings_room_code",
                table: "meetings",
                column: "room_code",
                unique: true,
                filter: "[room_code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UQ_consultations_meeting_room_code",
                table: "consultations",
                column: "meeting_room_code",
                unique: true,
                filter: "[meeting_room_code] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_meetings_room_code",
                table: "meetings");

            migrationBuilder.DropIndex(
                name: "UQ_consultations_meeting_room_code",
                table: "consultations");

            migrationBuilder.DropColumn(
                name: "room_code",
                table: "meetings");

            migrationBuilder.DropColumn(
                name: "meeting_room_code",
                table: "consultations");
        }
    }
}
