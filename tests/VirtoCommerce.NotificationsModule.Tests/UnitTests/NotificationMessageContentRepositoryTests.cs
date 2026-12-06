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
