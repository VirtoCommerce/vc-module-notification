using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VirtoCommerce.NotificationsModule.Data.SqlServer.Migrations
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
            // Each batch is committed on its own, so a large journal isn't locked for the whole update.
            migrationBuilder.Sql(@"DECLARE @BatchSize int = 10000;
WHILE 1 = 1
BEGIN
    UPDATE TOP (@BatchSize) [NotificationMessage] SET [Body] = '[REDACTED]'
    WHERE [Body] IS NOT NULL AND LEFT([Body], 10) <> '[REDACTED]' AND [Status] IN ('Sent', 'Error');
    IF @@ROWCOUNT = 0 BREAK;
END", suppressTransaction: true);
            migrationBuilder.Sql(@"DECLARE @BatchSize int = 10000;
WHILE 1 = 1
BEGIN
    UPDATE TOP (@BatchSize) [NotificationMessage] SET [Message] = '[REDACTED]'
    WHERE [Message] IS NOT NULL AND LEFT([Message], 10) <> '[REDACTED]' AND [Status] IN ('Sent', 'Error');
    IF @@ROWCOUNT = 0 BREAK;
END", suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The redacted content can't be restored.
        }
    }
}
