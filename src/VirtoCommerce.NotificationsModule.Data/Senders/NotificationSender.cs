using System;
using System.Linq;
using System.Threading.Tasks;
using Polly;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Exceptions;
using VirtoCommerce.NotificationsModule.Core.Extensions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Data.BackgroundJobs;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Exceptions;
using VirtoCommerce.Platform.Core.Jobs;

namespace VirtoCommerce.NotificationsModule.Data.Senders;

public class NotificationSender(
    INotificationTemplateRenderer notificationTemplateRender,
    INotificationMessageService notificationMessageService,
    INotificationMessageSenderFactory notificationMessageAccessor,
    INotificationMessageContentService notificationMessageContentService)
    : INotificationSender
{
    private const int MaxRetryAttempts = 1;

    public async Task ScheduleSendNotificationAsync(Notification notification)
    {
        if (notification.IsActive == true)
        {
            var message = await CreateMessageAsync(notification);

            await EnqueueNotificationSendingAsync(message.Id);
        }
    }

    public async Task<NotificationSendResult> SendNotificationAsync(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        if (notification.IsActive.GetValueOrDefault())
        {
            var message = await CreateMessageAsync(notification);

            return await TrySendNotificationMessageAsync(message.Id);
        }

        return new NotificationSendResult();
    }

    public void EnqueueNotificationSending(string messageId)
    {
        _ = EnqueueNotificationSendingAsync(messageId);
    }

    /// <summary>
    /// Enqueues delivery through the Background Jobs module. The payload carries the message id only.
    /// </summary>
    public virtual Task EnqueueNotificationSendingAsync(string messageId)
    {
        return BackgroundJob.Enqueue<SendNotificationMessageJob>(new SendNotificationMessagePayload { MessageId = messageId });
    }

    public virtual async Task<NotificationSendResult> TrySendNotificationMessageAsync(string messageId)
    {
        var result = new NotificationSendResult();

        var message = (await notificationMessageService.GetNotificationsMessageByIds([messageId])).FirstOrDefault();

        if (message == null)
        {
            result.ErrorMessage = $"Can't find notification message by {messageId}";
            return result;
        }

        if (message.Status == NotificationMessageStatus.Sent)
        {
            // A job can run twice (engine retry, at-least-once delivery): never send the same message again.
            result.IsSuccess = true;
            return result;
        }

        if (message.Status == NotificationMessageStatus.Error)
        {
            result.ErrorMessage = $"Can't send notification message by {messageId}. There are errors.";
            return result;
        }

        var restoreResult = await notificationMessageContentService.RestoreAsync(message);

        if (restoreResult == NotificationContentRestoreResult.Unavailable)
        {
            result.ErrorMessage = "Failed to send message.";
            message.LastSendAttemptDate = DateTime.UtcNow;
            message.LastSendError = "Content unavailable: it has expired or been deleted, or the Data Protection key ring isn't shared by all instances.";
            message.Status = NotificationMessageStatus.Error;
            await notificationMessageService.SaveNotificationMessagesAsync([message]);
            return result;
        }

        var policy = Policy.Handle<SentNotificationException>().WaitAndRetryAsync(MaxRetryAttempts, retryAttempt => TimeSpan.FromSeconds(Math.Pow(3, retryAttempt)));

        var policyResult = await policy.ExecuteAndCaptureAsync(() =>
        {
            message.LastSendAttemptDate = DateTime.UtcNow;
            message.SendAttemptCount++;
            return notificationMessageAccessor.GetSender(message).SendNotificationAsync(message);
        });

        if (policyResult.Outcome == OutcomeType.Successful)
        {
            result.IsSuccess = true;
            message.SendDate = DateTime.UtcNow;
            message.Status = NotificationMessageStatus.Sent;
        }
        else
        {
            result.ErrorMessage = "Failed to send message.";
            message.LastSendError = GetSendError(policyResult.FinalException);
            message.Status = NotificationMessageStatus.Error;
        }

        // The rendered content was only in memory for the sender: never save or publish it.
        if (restoreResult == NotificationContentRestoreResult.Restored || result.IsSuccess)
        {
            message.SetContentReference();
        }
        else if (restoreResult == NotificationContentRestoreResult.Legacy)
        {
            // A message created before the upgrade still holds its content in the journal. On failure, move the
            // content to the protected store (with the usual retention, so it can be resent) instead of saving it back.
            await notificationMessageContentService.StoreAsync(message);
        }

        await notificationMessageService.SaveNotificationMessagesAsync([message]);

        if (result.IsSuccess)
        {
            await notificationMessageContentService.DeleteAsync([message.Id]);
        }

        return result;
    }

    protected virtual async Task<NotificationMessage> CreateMessageAsync(Notification notification)
    {
        var message = AbstractTypeFactory<NotificationMessage>.TryCreateInstance($"{notification.Kind}Message");
        message.MaxSendAttemptCount = MaxRetryAttempts + 1;
        try
        {
            await notification.ToMessageAsync(message, notificationTemplateRender);
        }
        catch (Exception ex)
        {
            message.LastSendError = ex.ExpandExceptionMessage();
            message.Status = NotificationMessageStatus.Error;
        }

        // Move the rendered content to the protected store before the first save, so the journal row,
        // its change events and every reader only ever see the reference marker.
        message.Id ??= Guid.NewGuid().ToString();
        await notificationMessageContentService.StoreAsync(message);

        await notificationMessageService.SaveNotificationMessagesAsync([message]);

        return message;
    }

    /// <summary>
    /// Exception type and message only, truncated, so the journal holds no stack traces or other long diagnostics.
    /// </summary>
    protected virtual string GetSendError(Exception exception)
    {
        if (exception == null)
        {
            return null;
        }

        // Senders wrap provider errors in SentNotificationException(ex), whose message is ex.ToString(), stack trace
        // included. Keep only the text before the first stack frame.
        var messageLines = exception.Message
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .TakeWhile(line => !IsStackTraceLine(line));
        var error = $"{exception.GetType().FullName}: {string.Join(" ", messageLines)}";

        return error.Length > ModuleConstants.MessageContent.MaxSendErrorLength
            ? error[..ModuleConstants.MessageContent.MaxSendErrorLength]
            : error;
    }

    private static bool IsStackTraceLine(string line)
    {
        var trimmed = line.TrimStart();

        return trimmed.StartsWith("at ", StringComparison.Ordinal) ||
               trimmed.StartsWith("--- End of", StringComparison.Ordinal);
    }
}
