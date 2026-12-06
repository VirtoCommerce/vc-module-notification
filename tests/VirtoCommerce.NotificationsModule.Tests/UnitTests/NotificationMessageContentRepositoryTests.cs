using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.NotificationsModule.Data.Repositories;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

/// <summary>
/// Runs the repository's set-based queries (ExecuteDelete, ordering, batching, cascade) against a real relational
/// provider: SQLite in memory. The in-memory fake used by the other tests doesn't execute them.
/// </summary>
public sealed class NotificationMessageContentRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly DbContextOptions<NotificationDbContext> _options;

    public NotificationMessageContentRepositoryTests()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<NotificationDbContext>().UseSqlite(_connection).Options;

        using var context = new NotificationDbContext(_options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    [Fact]
    public async Task DeleteJournalEntriesAsync_DeletesOldestEntriesInBatches_WithAttachmentsAndContent()
    {
        var now = DateTime.UtcNow;
        await SeedMessageAsync("old-1", now.AddDays(-400), withAttachment: true);
        await SeedMessageAsync("old-2", now.AddDays(-399));
        await SeedMessageAsync("recent", now.AddDays(-1));

        var createdBefore = now.AddDays(-396);

        Assert.Equal(1, await CreateRepository().DeleteJournalEntriesAsync(createdBefore, 1, CancellationToken.None));
        Assert.Equal(["old-2", "recent"], MessageIds());

        Assert.Equal(1, await CreateRepository().DeleteJournalEntriesAsync(createdBefore, 1, CancellationToken.None));
        Assert.Equal(0, await CreateRepository().DeleteJournalEntriesAsync(createdBefore, 1, CancellationToken.None));

        await using var context = new NotificationDbContext(_options);
        Assert.Equal(["recent"], MessageIds());
        Assert.Empty(context.Set<EmailAttachmentEntity>());
        Assert.Equal(["recent"], context.Set<NotificationMessageContentEntity>().Select(x => x.MessageId).ToArray());
    }

    [Fact]
    public async Task DeleteExpiredAsync_DeletesOnlyExpiredContent_InBatches()
    {
        var now = DateTime.UtcNow;
        await SeedContentAsync("expired-1", now.AddMinutes(-10));
        await SeedContentAsync("expired-2", now.AddMinutes(-5));
        await SeedContentAsync("valid", now.AddMinutes(10));

        Assert.Equal(1, await CreateRepository().DeleteExpiredAsync(now, 1, CancellationToken.None));
        Assert.Equal(1, await CreateRepository().DeleteExpiredAsync(now, 1, CancellationToken.None));
        Assert.Equal(0, await CreateRepository().DeleteExpiredAsync(now, 1, CancellationToken.None));

        await using var context = new NotificationDbContext(_options);
        Assert.Equal(["valid"], context.Set<NotificationMessageContentEntity>().Select(x => x.MessageId).ToArray());
    }

    [Fact]
    public async Task DeleteByMessageIdsAsync_DeletesListedContentOnly()
    {
        var expiresAt = DateTime.UtcNow.AddHours(1);
        await SeedContentAsync("a", expiresAt);
        await SeedContentAsync("b", expiresAt);

        Assert.Equal(1, await CreateRepository().DeleteByMessageIdsAsync(["a"]));

        await using var context = new NotificationDbContext(_options);
        Assert.Equal(["b"], context.Set<NotificationMessageContentEntity>().Select(x => x.MessageId).ToArray());
    }

    [Fact]
    public async Task RedactEmailJournalContentAsync_RedactsDeliveredPlainContentOnly_InBatches()
    {
        var now = DateTime.UtcNow;
        await SeedJournalEmailAsync("sent-plain-1", "Sent", "<a href=\"https://shop/reset?token=1\">reset</a>", now.AddDays(-3));
        await SeedJournalEmailAsync("error-plain", "Error", "code 123456", now.AddDays(-2));
        await SeedJournalEmailAsync("pending-plain", "Pending", "pending body", now.AddDays(-2));
        await SeedJournalEmailAsync("sent-reference", "Sent", "[REDACTED] content-ref:sent-reference", now.AddDays(-1));
        await SeedJournalEmailAsync("sent-plain-2", "Sent", "short", now);

        // Windows of two entries in creation order: [sent-plain-1, error-plain or pending-plain], [..., sent-reference], [sent-plain-2]
        var first = await CreateRepository().RedactEmailJournalContentAsync(null, 2, CancellationToken.None);
        var second = await CreateRepository().RedactEmailJournalContentAsync(first.Last, 2, CancellationToken.None);
        var third = await CreateRepository().RedactEmailJournalContentAsync(second.Last, 2, CancellationToken.None);
        var fourth = await CreateRepository().RedactEmailJournalContentAsync(third.Last, 2, CancellationToken.None);

        Assert.Equal([2, 2, 1, 0], new[] { first.Scanned, second.Scanned, third.Scanned, fourth.Scanned });
        Assert.Equal(3, first.Redacted + second.Redacted + third.Redacted);
        Assert.Equal("sent-plain-2", third.Last.Id);

        await using var context = new NotificationDbContext(_options);
        var bodies = context.Set<EmailNotificationMessageEntity>().ToDictionary(x => x.Id, x => x.Body);
        Assert.Equal("[REDACTED]", bodies["sent-plain-1"]);
        Assert.Equal("[REDACTED]", bodies["error-plain"]);
        Assert.Equal("[REDACTED]", bodies["sent-plain-2"]);
        Assert.Equal("pending body", bodies["pending-plain"]);
        Assert.Equal("[REDACTED] content-ref:sent-reference", bodies["sent-reference"]);
    }

    [Fact]
    public async Task RedactSmsJournalContentAsync_RedactsDeliveredPlainText()
    {
        await using (var seed = new NotificationDbContext(_options))
        {
            seed.Add(new SmsNotificationMessageEntity { Id = "sms-sent", NotificationType = "TwoFactorSmsNotification", Status = "Sent", Message = "Your code is 123456", CreatedDate = DateTime.UtcNow });
            seed.Add(new SmsNotificationMessageEntity { Id = "sms-pending", NotificationType = "TwoFactorSmsNotification", Status = "Pending", Message = "Your code is 654321", CreatedDate = DateTime.UtcNow });
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var result = await CreateRepository().RedactSmsJournalContentAsync(null, 10, CancellationToken.None);

        Assert.Equal(2, result.Scanned);
        Assert.Equal(1, result.Redacted);
        await using var context = new NotificationDbContext(_options);
        var messages = context.Set<SmsNotificationMessageEntity>().ToDictionary(x => x.Id, x => x.Message);
        Assert.Equal("[REDACTED]", messages["sms-sent"]);
        Assert.Equal("Your code is 654321", messages["sms-pending"]);
    }

    private async Task SeedJournalEmailAsync(string id, string status, string body, DateTime createdDate)
    {
        await using var context = new NotificationDbContext(_options);
        context.Add(new EmailNotificationMessageEntity { Id = id, NotificationType = "ResetPasswordEmailNotification", Status = status, Body = body, CreatedDate = createdDate });
        await context.SaveChangesAsync();
    }

    private NotificationMessageContentRepository CreateRepository()
    {
        return new NotificationMessageContentRepository(new NotificationDbContext(_options));
    }

    private string[] MessageIds()
    {
        using var context = new NotificationDbContext(_options);
        return context.Set<NotificationMessageEntity>().OrderBy(x => x.Id).Select(x => x.Id).ToArray();
    }

    private async Task SeedMessageAsync(string id, DateTime createdDate, bool withAttachment = false)
    {
        await using var context = new NotificationDbContext(_options);

        var message = new EmailNotificationMessageEntity
        {
            Id = id,
            NotificationType = "OrderPaidEmailNotification",
            Status = "Sent",
            Body = "[REDACTED] content-ref:" + id,
            CreatedDate = createdDate,
        };
        if (withAttachment)
        {
            message.Attachments.Add(new EmailAttachmentEntity { Id = id + "-attachment", FileName = "invoice.pdf", Url = "https://files.example/invoice.pdf", CreatedDate = createdDate });
        }

        context.Add(message);
        context.Add(new NotificationMessageContentEntity { MessageId = id, ProtectedContent = "protected", ExpiresAt = DateTime.UtcNow.AddHours(1), CreatedDate = createdDate });

        await context.SaveChangesAsync();
    }

    private async Task SeedContentAsync(string messageId, DateTime expiresAt)
    {
        await using var context = new NotificationDbContext(_options);
        context.Add(new NotificationMessageContentEntity { MessageId = messageId, ProtectedContent = "protected", ExpiresAt = expiresAt, CreatedDate = DateTime.UtcNow });
        await context.SaveChangesAsync();
    }
}
