using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.Platform.Data.Infrastructure;

namespace VirtoCommerce.NotificationsModule.Data.Repositories;

public class NotificationMessageContentRepository(NotificationDbContext dbContext)
    : DbContextRepositoryBase<NotificationDbContext>(dbContext), INotificationMessageContentRepository
{
    private static readonly string _pendingStatus = nameof(NotificationMessageStatus.Pending);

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

    public virtual async Task<int> RedactLegacyContentAsync(string marker, int batchSize, CancellationToken cancellationToken)
    {
        // Finished messages, plus pending ones older than a day: a token in them has expired and the send job is gone.
        var stalePendingBefore = DateTime.UtcNow.AddDays(-1);

        var emailIds = await DbContext.Set<EmailNotificationMessageEntity>()
            .Where(x => x.Body != null && !x.Body.StartsWith(marker))
            .Where(x => x.Status != _pendingStatus || x.CreatedDate < stalePendingBefore)
            .Select(x => x.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        var updated = 0;

        if (emailIds.Count > 0)
        {
            updated += await DbContext.Set<EmailNotificationMessageEntity>()
                .Where(x => emailIds.Contains(x.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Body, marker), cancellationToken);
        }

        var smsIds = await DbContext.Set<SmsNotificationMessageEntity>()
            .Where(x => x.Message != null && !x.Message.StartsWith(marker))
            .Where(x => x.Status != _pendingStatus || x.CreatedDate < stalePendingBefore)
            .Select(x => x.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (smsIds.Count > 0)
        {
            updated += await DbContext.Set<SmsNotificationMessageEntity>()
                .Where(x => smsIds.Contains(x.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Message, marker), cancellationToken);
        }

        return updated;
    }
}
