using System;
using System.ComponentModel.DataAnnotations;

namespace VirtoCommerce.NotificationsModule.Data.Model;

/// <summary>
/// Rendered content of a notification message, kept outside the journal and only until delivery.
/// One row per message at most; the row is deleted after a successful send or once <see cref="ExpiresAt"/> passes.
/// </summary>
public class NotificationMessageContentEntity
{
    /// <summary>
    /// Id of the <see cref="NotificationMessageEntity"/> the content belongs to. No foreign key: the content is
    /// written before the message, and orphaned rows are removed by expiry.
    /// </summary>
    [Key]
    [StringLength(128)]
    public string MessageId { get; set; }

    /// <summary>
    /// Message kind, for example EmailNotification or SmsNotification.
    /// </summary>
    [StringLength(64)]
    public string Kind { get; set; }

    /// <summary>
    /// The content, always protected with a time-limited Data Protection payload. Encryption can't be turned off.
    /// </summary>
    public string ProtectedContent { get; set; }

    /// <summary>
    /// UTC time after which the content must not be used. Drives the purge job and is also embedded in the protected payload.
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedDate { get; set; }
}
