using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.NotificationsModule.Core.Extensions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;

namespace VirtoCommerce.NotificationsModule.Data.Services;

public class NotificationMessageResendService(
    INotificationMessageService notificationMessageService,
    INotificationMessageContentService notificationMessageContentService,
    INotificationSender notificationSender)
    : INotificationMessageResendService
{
    public virtual Task<NotificationResendResult> ResendAsync(IList<string> messageIds)
    {
        ArgumentNullException.ThrowIfNull(messageIds);

        return ResendInternalAsync(messageIds);
    }

    private async Task<NotificationResendResult> ResendInternalAsync(IList<string> messageIds)
    {
        var result = new NotificationResendResult();

        var messages = await notificationMessageService.GetNotificationsMessageByIds(messageIds.ToArray());
        if (messages.Length == 0)
        {
            return result;
        }

        result.MessagesFound = true;

        // The journal holds only a reference to the content. Resend works while the content is still kept
        // (until the original is delivered, or until it expires after an error); a secret is never replayed after that.
        var copiedContentIds = new List<string>();

        foreach (var message in messages)
        {
            if (!await PrepareCopyAsync(message, Guid.NewGuid().ToString()))
            {
                result.UnavailableMessageIds.Add(message.Id);
                continue;
            }

            copiedContentIds.Add(message.Id);
        }

        if (result.UnavailableMessageIds.Count > 0)
        {
            await notificationMessageContentService.DeleteAsync(copiedContentIds);
            return result;
        }

        foreach (var message in messages)
        {
            ResetDeliveryState(message);
        }

        await notificationMessageService.SaveNotificationMessagesAsync(messages);

        foreach (var message in messages)
        {
            notificationSender.EnqueueNotificationSending(message.Id);
            result.NewMessageIds.Add(message.Id);
        }

        return result;
    }

    /// <summary>
    /// Gives the message the new id and makes its content available under it. Returns <c>false</c> when the content
    /// is no longer kept.
    /// </summary>
    protected virtual async Task<bool> PrepareCopyAsync(NotificationMessage message, string targetMessageId)
    {
        if (message.HasContentReference())
        {
            if (!await notificationMessageContentService.CopyAsync(message.Id, targetMessageId))
            {
                return false;
            }

            message.Id = targetMessageId;
            message.SetContentReference();
            return true;
        }

        if (message.IsContentRedacted)
        {
            return false;
        }

        // The content never went through the protected store (the message was saved directly):
        // move it there before the copy is saved, so the journal and its events only see the marker.
        message.Id = targetMessageId;
        await notificationMessageContentService.StoreAsync(message);
        return true;
    }

    protected virtual void ResetDeliveryState(NotificationMessage message)
    {
        message.CreatedDate = DateTime.UtcNow;
        message.Status = NotificationMessageStatus.Pending;
        message.SendAttemptCount = 0;
        message.LastSendAttemptDate = null;
        message.LastSendError = null;
        message.SendDate = null;
    }
}
