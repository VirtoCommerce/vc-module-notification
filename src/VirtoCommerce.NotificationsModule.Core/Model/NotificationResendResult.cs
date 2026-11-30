using System.Collections.Generic;

namespace VirtoCommerce.NotificationsModule.Core.Model;

public class NotificationResendResult
{
    /// <summary>
    /// False when none of the requested messages exist.
    /// </summary>
    public bool MessagesFound { get; set; }

    /// <summary>
    /// Messages whose content has expired, was deleted after delivery, or was redacted. When not empty, nothing was resent.
    /// </summary>
    public IList<string> UnavailableMessageIds { get; set; } = new List<string>();

    /// <summary>
    /// Ids of the new messages scheduled for delivery.
    /// </summary>
    public IList<string> NewMessageIds { get; set; } = new List<string>();

    public bool IsSuccess => MessagesFound && UnavailableMessageIds.Count == 0;
}
