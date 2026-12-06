using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.Platform.Data.Infrastructure;

namespace VirtoCommerce.NotificationsModule.Data.Repositories;

public class NotificationMessageContentRepository(NotificationDbContext dbContext)
    : DbContextRepositoryBase<NotificationDbContext>(dbContext), INotificationMessageContentRepository
{
    private const string RedactedMarker = ModuleConstants.MessageContent.RedactedMarker;
    private static readonly string[] _deliveredStatuses = [nameof(NotificationMessageStatus.Sent), nameof(NotificationMessageStatus.Error)];

    public IQueryable<NotificationMessageContentEntity> MessageContents => DbContext.Set<NotificationMessageContentEntity>();

    public virtual Task<NotificationMessageContentEntity> GetByMessageIdAsync(string messageId)
    {
        ArgumentNullException.ThrowIfNull(messageId);

        return MessageContents.FirstOrDefaultAsync(x => x.MessageId == messageId);
    }

    public virtual Task<int> DeleteByMessageIdsAsync(IList<string> messageIds)
    {
        ArgumentNullException.ThrowIfNull(messageIds);

        if (messageIds.Count == 0)
        {
            return Task.FromResult(0);
        }

        return MessageContents.Where(x => messageIds.Contains(x.MessageId)).ExecuteDeleteAsync();
    }

    public virtual async Task<int> DeleteExpiredAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken)
    {
        var ids = await MessageContents
            .Where(x => x.ExpiresAt < utcNow)
            .OrderBy(x => x.ExpiresAt)
            .Select(x => x.MessageId)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (ids.Count == 0)
        {
            return 0;
        }

        return await MessageContents.Where(x => ids.Contains(x.MessageId)).ExecuteDeleteAsync(cancellationToken);
    }

    public virtual async Task<int> DeleteJournalEntriesAsync(DateTime createdBefore, int batchSize, CancellationToken cancellationToken)
    {
        var ids = await DbContext.Set<NotificationMessageEntity>()
            .Where(x => x.CreatedDate < createdBefore)
            .OrderBy(x => x.CreatedDate)
            .Select(x => x.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (ids.Count == 0)
        {
            return 0;
        }

        await MessageContents.Where(x => ids.Contains(x.MessageId)).ExecuteDeleteAsync(cancellationToken);

        // Attachments go with their message through the ON DELETE CASCADE foreign key.
        return await DbContext.Set<NotificationMessageEntity>().Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    public virtual async Task<JournalRedactionBatch> RedactEmailJournalContentAsync(JournalRedactionPosition after, int batchSize, CancellationToken cancellationToken)
    {
        var window = await GetNextWindowAsync(DbContext.Set<EmailNotificationMessageEntity>(), after, batchSize, cancellationToken);
        if (window.Count == 0)
        {
            return new JournalRedactionBatch(0, 0, after);
        }

        var ids = window.Select(x => x.Id).ToList();

        // Substring, not StartsWith: LIKE isn't available on the case-insensitive collation of the PostgreSQL column.
        var redacted = await DbContext.Set<EmailNotificationMessageEntity>()
            .Where(x => ids.Contains(x.Id) && _deliveredStatuses.Contains(x.Status))
            .Where(x => x.Body != null && x.Body.Substring(0, RedactedMarker.Length) != RedactedMarker)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Body, RedactedMarker), cancellationToken);

        return new JournalRedactionBatch(window.Count, redacted, window[^1]);
    }

    public virtual async Task<JournalRedactionBatch> RedactSmsJournalContentAsync(JournalRedactionPosition after, int batchSize, CancellationToken cancellationToken)
    {
        var window = await GetNextWindowAsync(DbContext.Set<SmsNotificationMessageEntity>(), after, batchSize, cancellationToken);
        if (window.Count == 0)
        {
            return new JournalRedactionBatch(0, 0, after);
        }

        var ids = window.Select(x => x.Id).ToList();

        var redacted = await DbContext.Set<SmsNotificationMessageEntity>()
            .Where(x => ids.Contains(x.Id) && _deliveredStatuses.Contains(x.Status))
            .Where(x => x.Message != null && x.Message.Substring(0, RedactedMarker.Length) != RedactedMarker)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Message, RedactedMarker), cancellationToken);

        return new JournalRedactionBatch(window.Count, redacted, window[^1]);
    }

    /// <summary>
    /// Keyset window over (CreatedDate, Id), served by the CreatedDate index: every batch costs the same however large the journal is.
    /// </summary>
    private static Task<List<JournalRedactionPosition>> GetNextWindowAsync<TEntity>(IQueryable<TEntity> messages, JournalRedactionPosition after, int batchSize, CancellationToken cancellationToken)
        where TEntity : NotificationMessageEntity
    {
        if (after != null)
        {
            messages = messages.Where(x => x.CreatedDate > after.CreatedDate || (x.CreatedDate == after.CreatedDate && string.Compare(x.Id, after.Id) > 0));
        }

        return messages
            .OrderBy(x => x.CreatedDate)
            .ThenBy(x => x.Id)
            .Select(x => new JournalRedactionPosition(x.CreatedDate, x.Id))
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }
}
