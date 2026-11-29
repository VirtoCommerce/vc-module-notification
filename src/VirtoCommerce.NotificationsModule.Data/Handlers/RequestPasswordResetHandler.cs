using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using VirtoCommerce.NotificationsModule.Core.Extensions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Core.Types;
using VirtoCommerce.NotificationsModule.Data.BackgroundJobs;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Security.Events;

namespace VirtoCommerce.NotificationsModule.Data.Handlers;

/// <summary>
/// Sends the password-reset email. The event carries the reset link, so it is rendered and stored right away
/// (content goes to the protected store) and never serialized into a background job payload; only the message id
/// is enqueued for delivery.
/// </summary>
public class RequestPasswordResetHandler(
    INotificationSearchService notificationSearchService,
    INotificationSender notificationSender,
    IOptions<EmailSendingOptions> emailSendingOptions)
    : IEventHandler<UserRequestPasswordResetEvent>
{
    public Task Handle(UserRequestPasswordResetEvent message)
    {
        return SendResetPasswordNotificationAsync(message);
    }

    /// <summary>
    /// Kept for background jobs enqueued by an earlier version, which reference this method by name.
    /// </summary>
    // Signature is byte-identical on purpose: Hangfire persists a queued job as type name + method name +
    // parameter types + serialized args, so changing any of them would strand already-queued entries as Failed.
    [Obsolete("Enqueued indirectly by legacy Hangfire jobs only; new work is sent by Handle.", DiagnosticId = "VC0015", UrlFormat = "https://docs.virtocommerce.org/products/products-virto3-versions")]
    public Task TryToSendNotificationsAsync(UserRequestPasswordResetEvent argument)
    {
        return SendResetPasswordNotificationAsync(argument);
    }

    /// <summary>
    /// Renders the reset email and schedules delivery. Shared with <see cref="SendResetPasswordNotificationJob"/>,
    /// which drains payloads queued by earlier versions.
    /// </summary>
    protected virtual Task SendResetPasswordNotificationAsync(UserRequestPasswordResetEvent argument)
    {
        ArgumentNullException.ThrowIfNull(argument);

        return SendResetPasswordNotificationInternalAsync(argument);
    }

    private async Task SendResetPasswordNotificationInternalAsync(UserRequestPasswordResetEvent argument)
    {
        var notification = await notificationSearchService.GetNotificationAsync<ResetPasswordEmailNotification>();
        notification.Url = argument.CallbackUrl;
        notification.From = emailSendingOptions.Value.DefaultSender;
        notification.To = argument.User.Email;

        await notificationSender.ScheduleSendNotificationAsync(notification);
    }
}
