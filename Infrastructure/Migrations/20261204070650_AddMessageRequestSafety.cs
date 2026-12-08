using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMessageRequestSafety : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_messages_sender_id",
                table: "messages");

            migrationBuilder.DropIndex(
                name: "IX_messages_thread_id",
                table: "messages");

            migrationBuilder.AddColumn<Guid>(
                name: "client_request_id",
                table: "messages",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_messages_thread_id_id",
                table: "messages",
                columns: new[] { "thread_id", "id" });

            migrationBuilder.CreateIndex(
                name: "UX_messages_sender_request",
                table: "messages",
                columns: new[] { "sender_id", "client_request_id" },
                unique: true,
                filter: "[client_request_id] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_messages_thread_id_id",
                table: "messages");

            migrationBuilder.DropIndex(
                name: "UX_messages_sender_request",
                table: "messages");

            migrationBuilder.DropColumn(
                name: "client_request_id",
                table: "messages");

            migrationBuilder.CreateIndex(
                name: "IX_messages_sender_id",
                table: "messages",
                column: "sender_id");

            migrationBuilder.CreateIndex(
                name: "IX_messages_thread_id",
                table: "messages",
                column: "thread_id");
        }
    }
}
