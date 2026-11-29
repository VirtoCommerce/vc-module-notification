using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VirtoCommerce.NotificationsModule.Core.Extensions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Core.Types;
using VirtoCommerce.NotificationsModule.Data.BackgroundJobs;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Security.Events;

namespace VirtoCommerce.NotificationsModule.Data.Handlers
{
    /// <summary>
    /// Sends the password-reset email. The event carries the reset link, so it is rendered and stored right away
    /// (content goes to the protected store) and never serialized into a background job payload; only the message id
    /// is enqueued for delivery. Errors are logged and not passed to the event publisher, as when the work was queued.
    /// </summary>
    public class RequestPasswordResetHandler(
        INotificationSearchService notificationSearchService,
        INotificationSender notificationSender,
        IOptions<EmailSendingOptions> emailSendingOptions,
        ILogger<RequestPasswordResetHandler> logger)
        : IEventHandler<UserRequestPasswordResetEvent>
    {
        public async Task Handle(UserRequestPasswordResetEvent message)
        {
            try
            {
                await SendResetPasswordNotificationAsync(message);
            }
            catch (Exception ex)
            {
                // The reset request itself must not fail because of a template or delivery setup error.
                logger.LogError(ex, "Can't schedule the password reset email for user {UserId}.", message?.User?.Id);
            }
        }

        /// <summary>
        /// Kept for background jobs enqueued by an earlier version, which reference this method by name.
        /// </summary>
        // Signature is byte-identical on purpose: Hangfire persists a queued job as type name + method name +
        // parameter types + serialized args, so changing any of them would strand already-queued entries as Failed.
        [Obsolete("Called only by Hangfire jobs queued by earlier versions; new work is sent by Handle.", DiagnosticId = "VC0016", UrlFormat = "https://docs.virtocommerce.org/products/products-virto3-versions")]
        public Task TryToSendNotificationsAsync(UserRequestPasswordResetEvent argument)
        {
            return SendResetPasswordNotificationAsync(argument);
        }

        /// <summary>
        /// Renders the reset email and schedules delivery. <see cref="SendResetPasswordNotificationJob"/>, which drains
        /// payloads queued by earlier versions, has its own copy of this logic, so an override doesn't apply to it.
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
}
