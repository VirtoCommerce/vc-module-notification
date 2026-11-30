using System;
using System.Collections.Generic;
using System.Linq;

namespace VirtoCommerce.NotificationsModule.Core.Model
{
    /// <summary>
    /// Email - Kind of message notification
    /// </summary>
    public class EmailNotificationMessage : NotificationMessage
    {
        public EmailNotificationMessage()
        {
            Attachments = new List<EmailAttachment>();
        }

        public override string Kind => nameof(EmailNotification);

        /// <summary>
        /// Sender of Notification
        /// </summary>
        public string From { get; set; }

        /// <summary>
        /// Recipient of Notification
        /// </summary>
        public string To { get; set; }

        /// <summary>
        /// Array of CC recipients
        /// </summary>
        public string[] CC { get; set; }

        /// <summary>
        /// Array of BCC recipients
        /// </summary>
        public string[] BCC { get; set; }

        /// <summary>
        /// Allows to specify a Reply-To address
        /// </summary>
        public string ReplyTo { get; set; }

        /// <summary>
        /// Subject of Notification
        /// </summary>
        public string Subject { get; set; }

        /// <summary>
        /// Body of Notification.
        /// Stored and returned as a "[REDACTED]" marker; the rendered body exists only during delivery.
        /// </summary>
        [Obsolete("Journal APIs return a \"[REDACTED]\" marker. The rendered body is kept in a separate protected store until delivery " +
                  "and is set here only while the message is passed to INotificationMessageSender.",
                  DiagnosticId = "VC0016", UrlFormat = "https://docs.virtocommerce.org/products/products-virto3-versions")]
        public string Body { get; set; }

        public IList<EmailAttachment> Attachments { get; set; }

        public override string GetRenderedContent()
        {
            #pragma warning disable VC0016
            return Body;
            #pragma warning restore VC0016
        }

        public override void SetRenderedContent(string content)
        {
            #pragma warning disable VC0016
            Body = content;
            #pragma warning restore VC0016
        }

        #region ICloneable members

        public override object Clone()
        {
            var result = base.Clone() as EmailNotificationMessage;

            result.Attachments = Attachments?.Select(x => x.Clone()).OfType<EmailAttachment>().ToList();

            return result;
        }

        #endregion
    }
}
