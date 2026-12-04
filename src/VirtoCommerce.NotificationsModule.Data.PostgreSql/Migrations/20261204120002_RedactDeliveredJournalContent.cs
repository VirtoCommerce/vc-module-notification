using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VirtoCommerce.NotificationsModule.Data.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class RedactDeliveredJournalContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Messages delivered (or failed) before the content isolation was introduced still hold their rendered
            // content in the journal. Replace it with the redaction marker. Pending messages are left as they are:
            // they are redacted once delivered. Messages that already hold a marker or a reference are not touched.
            migrationBuilder.Sql(@"UPDATE ""NotificationMessage"" SET ""Body"" = '[REDACTED]'
WHERE ""Body"" IS NOT NULL AND left(""Body"", 10) <> '[REDACTED]' AND ""Status"" IN ('Sent', 'Error')");
            migrationBuilder.Sql(@"UPDATE ""NotificationMessage"" SET ""Message"" = '[REDACTED]'
WHERE ""Message"" IS NOT NULL AND left(""Message"", 10) <> '[REDACTED]' AND ""Status"" IN ('Sent', 'Error')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The redacted content can't be restored.
        }
    }
}
