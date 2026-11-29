using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.Platform.Data.Infrastructure;

namespace VirtoCommerce.NotificationsModule.Data.Repositories;

public class NotificationMessageContentRepository(NotificationDbContext dbContext)
    : DbContextRepositoryBase<NotificationDbContext>(dbContext), INotificationMessageContentRepository
{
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
}
