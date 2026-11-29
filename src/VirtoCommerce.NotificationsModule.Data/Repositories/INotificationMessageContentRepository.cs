using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.NotificationsModule.Data.Repositories;

public interface INotificationMessageContentRepository : IRepository
{
    IQueryable<NotificationMessageContentEntity> MessageContents { get; }

    Task<NotificationMessageContentEntity> GetByMessageIdAsync(string messageId);

    Task<int> DeleteByMessageIdsAsync(IList<string> messageIds);

    Task<int> DeleteExpiredAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the rendered content of finished messages created before the protected store existed with the
    /// redaction marker. Returns the number of updated messages; call until it returns 0.
    /// </summary>
    Task<int> RedactLegacyContentAsync(string marker, int batchSize, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes journal entries created before <paramref name="createdBefore"/>, with their attachments (database cascade)
    /// and any stored content. Returns the number of deleted entries; call until it returns 0.
    /// </summary>
    Task<int> DeleteJournalEntriesAsync(DateTime createdBefore, int batchSize, CancellationToken cancellationToken);
}
