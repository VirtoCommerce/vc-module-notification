using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VirtoCommerce.NotificationsModule.Core.Model;

namespace VirtoCommerce.NotificationsModule.Core.Services;

/// <summary>
/// Keeps the rendered content of notification messages outside the journal, encrypted and only until delivery.
/// For the delivery path only: don't expose it through REST, GraphQL or events.
/// </summary>
public interface INotificationMessageContentService
{
    /// <summary>
    /// Moves the rendered content of <paramref name="message"/> into the protected store and replaces it on the message
    /// with a reference marker. The message must have an <c>Id</c>.
    /// Messages without content (for example, a failed render) are left unchanged.
    /// </summary>
    Task StoreAsync(NotificationMessage message);

    /// <summary>
    /// Puts the rendered content back on <paramref name="message"/>, in memory only, so a sender can deliver it.
    /// </summary>
    Task<NotificationContentRestoreResult> RestoreAsync(NotificationMessage message);

    /// <summary>
    /// Copies the stored content of one message to another, keeping its expiry. Returns <c>false</c> when there is no
    /// content to copy (expired or already deleted).
    /// </summary>
    Task<bool> CopyAsync(string sourceMessageId, string targetMessageId);

    /// <summary>
    /// Deletes the stored content of the given messages. The messages themselves are never deleted.
    /// </summary>
    Task DeleteAsync(IList<string> messageIds);

    /// <summary>
    /// Deletes stored content whose expiry has passed. Returns the number of deleted rows.
    /// </summary>
    Task<int> PurgeExpiredAsync(int batchSize, CancellationToken cancellationToken);
}

public enum NotificationContentRestoreResult
{
    /// <summary>
    /// The content was read from the protected store and set on the message.
    /// </summary>
    Restored,

    /// <summary>
    /// The message still holds rendered content (created before the protected store existed); nothing to restore.
    /// </summary>
    Legacy,

    /// <summary>
    /// The content expired, was deleted, or can't be decrypted (for example, the Data Protection key ring isn't shared).
    /// </summary>
    Unavailable,
}
