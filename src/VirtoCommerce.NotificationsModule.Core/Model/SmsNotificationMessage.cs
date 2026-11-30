using System;

namespace VirtoCommerce.NotificationsModule.Core.Model
{
    /// <summary>
    /// Sms - Kind of message notification
    /// </summary>
    public class SmsNotificationMessage : NotificationMessage
    {
        public override string Kind => nameof(SmsNotification);

        /// <summary>
        /// Number of recipient Sms notification
        /// </summary>
        public string Number { get; set; }

        /// <summary>
        /// Message of Sms Notification.
        /// Stored and returned as a "[REDACTED]" marker; the rendered text exists only during delivery.
        /// </summary>
        [Obsolete("Journal APIs return a \"[REDACTED]\" marker. The rendered text is kept in a separate protected store until delivery " +
                  "and is set here only while the message is passed to INotificationMessageSender.",
                  DiagnosticId = "VC0016", UrlFormat = "https://docs.virtocommerce.org/products/products-virto3-versions")]
        public string Message { get; set; }

        public override string GetRenderedContent()
        {
            #pragma warning disable VC0016
            return Message;
            #pragma warning restore VC0016
        }

        public override void SetRenderedContent(string content)
        {
            #pragma warning disable VC0016
            Message = content;
            #pragma warning restore VC0016
        }
    }
}
