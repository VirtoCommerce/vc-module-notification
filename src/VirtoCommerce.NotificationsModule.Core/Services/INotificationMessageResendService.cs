using System.Collections.Generic;
using System.Threading.Tasks;
using VirtoCommerce.NotificationsModule.Core.Model;

namespace VirtoCommerce.NotificationsModule.Core.Services;

/// <summary>
/// Resends journal messages as new messages, while their content is still kept in the protected store.
/// </summary>
public interface INotificationMessageResendService
{
    /// <summary>
    /// Creates a copy of each message with a new id, its content copied in the protected store, and schedules delivery.
    /// Nothing is saved when the content of any message is no longer available.
    /// </summary>
    Task<NotificationResendResult> ResendAsync(IList<string> messageIds);
}
