using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.NotificationsModule.Data.Repositories;
using VirtoCommerce.Platform.Core.Domain;

namespace VirtoCommerce.NotificationsModule.Tests.Common;

/// <summary>
/// In-memory stand-in for the content table, shared by every repository instance a test creates.
/// </summary>
public class InMemoryNotificationMessageContentRepository : INotificationMessageContentRepository, IUnitOfWork
{
    public Dictionary<string, NotificationMessageContentEntity> Store { get; } = new();

    public IUnitOfWork UnitOfWork => this;

    public IQueryable<NotificationMessageContentEntity> MessageContents => Store.Values.AsQueryable();

    public Task<NotificationMessageContentEntity> GetByMessageIdAsync(string messageId)
    {
        return Task.FromResult(Store.GetValueOrDefault(messageId));
    }

    public Task<int> DeleteByMessageIdsAsync(IList<string> messageIds)
    {
        return Task.FromResult(messageIds.Count(id => Store.Remove(id)));
    }

    public Task<int> DeleteExpiredAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken)
    {
        var expired = Store.Values.Where(x => x.ExpiresAt < utcNow).Take(batchSize).Select(x => x.MessageId).ToList();
        expired.ForEach(id => Store.Remove(id));
        return Task.FromResult(expired.Count);
    }

    /// <summary>
    /// Journal entries as message id and creation time, for the journal retention job.
    /// </summary>
    public Dictionary<string, DateTime> JournalEntries { get; } = new();

    public Task<JournalRedactionBatch> RedactEmailJournalContentAsync(JournalRedactionPosition after, int batchSize, CancellationToken cancellationToken)
    {
        return Task.FromResult(new JournalRedactionBatch(0, 0, after));
    }

    public Task<JournalRedactionBatch> RedactSmsJournalContentAsync(JournalRedactionPosition after, int batchSize, CancellationToken cancellationToken)
    {
        return Task.FromResult(new JournalRedactionBatch(0, 0, after));
    }

    public Task<int> DeleteJournalEntriesAsync(DateTime createdBefore, int batchSize, CancellationToken cancellationToken)
    {
        var ids = JournalEntries.Where(x => x.Value < createdBefore).Take(batchSize).Select(x => x.Key).ToList();
        foreach (var id in ids)
        {
            JournalEntries.Remove(id);
            Store.Remove(id);
        }

        return Task.FromResult(ids.Count);
    }

    public void Add<T>(T item) where T : class
    {
        if (item is NotificationMessageContentEntity entity)
        {
            Store[entity.MessageId] = entity;
        }
    }

    public void Attach<T>(T item) where T : class
    {
    }

    public void Update<T>(T item) where T : class
    {
    }

    public void Remove<T>(T item) where T : class
    {
        if (item is NotificationMessageContentEntity entity)
        {
            Store.Remove(entity.MessageId);
        }
    }

    public int Commit() => 0;

    public Task<int> CommitAsync() => Task.FromResult(0);

    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}
