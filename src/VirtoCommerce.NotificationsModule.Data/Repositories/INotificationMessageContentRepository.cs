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
    /// Deletes journal entries created before <paramref name="createdBefore"/>, with their attachments (database cascade)
    /// and any stored content. Returns the number of deleted entries; call until it returns 0.
    /// </summary>
    Task<int> DeleteJournalEntriesAsync(DateTime createdBefore, int batchSize, CancellationToken cancellationToken);

    /// <summary>
    /// Walks the next <paramref name="batchSize"/> e-mail journal entries after <paramref name="after"/> (in creation order; from the start
    /// when <c>null</c>) and replaces the rendered body of those sent or failed entries that still hold it (entries written before
    /// content isolation) with the redaction marker. Call with the returned position until no entry is scanned.
    /// </summary>
    Task<JournalRedactionBatch> RedactEmailJournalContentAsync(JournalRedactionPosition after, int batchSize, CancellationToken cancellationToken);

    /// <summary>
    /// Same as <see cref="RedactEmailJournalContentAsync"/> for the text of SMS journal entries.
    /// </summary>
    Task<JournalRedactionBatch> RedactSmsJournalContentAsync(JournalRedactionPosition after, int batchSize, CancellationToken cancellationToken);
}

/// <summary>
/// Position of a journal entry in creation order.
/// </summary>
public record JournalRedactionPosition(DateTime CreatedDate, string Id);

/// <summary>
/// Result of one redaction batch: the number of scanned and redacted entries and the position of the last scanned one.
/// </summary>
public record JournalRedactionBatch(int Scanned, int Redacted, JournalRedactionPosition Last);
