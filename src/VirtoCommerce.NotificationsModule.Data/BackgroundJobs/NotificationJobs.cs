using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using VirtoCommerce.NotificationsModule.Core.Extensions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Core.Types;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Security.Events;

namespace VirtoCommerce.NotificationsModule.Data.BackgroundJobs;

/// <summary>
/// Payload of <see cref="SendResetPasswordNotificationJob"/>. Holds the whole event, reset link included, so it is no
/// longer enqueued: <see cref="Handlers.RequestPasswordResetHandler"/> renders the email directly. Kept only to read
/// payloads that earlier versions already put in the queue.
/// </summary>
[Obsolete("Only reads reset-password payloads queued by earlier versions; RequestPasswordResetHandler no longer enqueues it.", DiagnosticId = "VC0016", UrlFormat = "https://docs.virtocommerce.org/products/products-virto3-versions")]
public class SendResetPasswordNotificationPayload
{
    public UserRequestPasswordResetEvent Event { get; set; }
}

/// <summary>
/// Drains reset-password jobs that earlier versions enqueued with the event in the payload. New resets don't use this
/// job. Registered as not triggerable, so it can't be started by name with an arbitrary address and link.
/// Remove once no such job can still be pending.
/// </summary>
[Obsolete("Only drains reset-password jobs queued by earlier versions; RequestPasswordResetHandler no longer enqueues it.", DiagnosticId = "VC0016", UrlFormat = "https://docs.virtocommerce.org/products/products-virto3-versions")]
public class SendResetPasswordNotificationJob(
    INotificationSearchService notificationSearchService,
    INotificationSender notificationSender,
    IOptions<EmailSendingOptions> emailSendingOptions) : IBackgroundJobHandler<SendResetPasswordNotificationPayload>
{
    public async Task Execute(SendResetPasswordNotificationPayload payload, IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var argument = payload.Event;

        var notification = await notificationSearchService.GetNotificationAsync<ResetPasswordEmailNotification>();
        notification.Url = argument.CallbackUrl;
        notification.From = emailSendingOptions.Value.DefaultSender;
        notification.To = argument.User.Email;

        await notificationSender.ScheduleSendNotificationAsync(notification);
    }
}

public class SendNotificationMessagePayload
{
    public string MessageId { get; set; }
}

/// <summary>
/// Engine-agnostic replacement for the former Hangfire
/// <c>IBackgroundJobClient.Enqueue(() =&gt; TrySendNotificationMessageAsync(messageId))</c>.
/// </summary>
public class SendNotificationMessageJob(INotificationSender notificationSender)
    : IBackgroundJobHandler<SendNotificationMessagePayload>
{
    public Task Execute(SendNotificationMessagePayload payload, IJobExecutionContext context, CancellationToken cancellationToken = default)
        => notificationSender.TrySendNotificationMessageAsync(payload.MessageId);
}
