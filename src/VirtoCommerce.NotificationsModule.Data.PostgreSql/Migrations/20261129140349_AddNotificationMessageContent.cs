using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VirtoCommerce.NotificationsModule.Data.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationMessageContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NotificationMessageContent",
                columns: table => new
                {
                    MessageId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ProtectedContent = table.Column<string>(type: "text", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationMessageContent", x => x.MessageId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationMessageContent_ExpiresAt",
                table: "NotificationMessageContent",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationMessage_CreatedDate",
                table: "NotificationMessage",
                column: "CreatedDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationMessage_CreatedDate",
                table: "NotificationMessage");

            migrationBuilder.DropTable(
                name: "NotificationMessageContent");
        }
    }
}
