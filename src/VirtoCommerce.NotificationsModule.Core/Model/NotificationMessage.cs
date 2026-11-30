using System;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.NotificationsModule.Core.Model
{
    /// <summary>
    /// Base class for message of a notification with information about sending
    /// </summary>
    public abstract class NotificationMessage : AuditableEntity, IHasLanguageCode, ICloneable
    {
        public abstract string Kind { get; }

        /// <summary>
        /// Discriminator of NotificationMessage, name of real message descendant
        /// </summary>
        public string Type => $"{Kind}Message";

        /// <summary>
        /// For detecting owner
        /// </summary>
        public TenantIdentity TenantIdentity { get; set; }

        /// <summary>
        /// Id of Notification
        /// </summary>
        public string NotificationId { get; set; }

        /// <summary>
        /// Type of Notification
        /// </summary>
        public string NotificationType { get; set; }

        /// <summary>
        /// Count of sending attempt
        /// </summary>
        public int SendAttemptCount { get; set; }

        /// <summary>
        /// Max count of sending attempt
        /// </summary>
        public int MaxSendAttemptCount { get; set; }

        /// <summary>
        /// The last error of sending
        /// </summary>
        public string LastSendError { get; set; }

        /// <summary>
        /// The last date of sending attempt
        /// </summary>
        public DateTime? LastSendAttemptDate { get; set; }

        /// <summary>
        /// Date of sending
        /// </summary>
        public DateTime? SendDate { get; set; }

        /// <summary>
        /// Code of language
        /// </summary>
        public string LanguageCode { get; set; }

        /// <summary>
        /// Status of message
        /// </summary>
        public NotificationMessageStatus Status { get; set; }

        /// <summary>
        /// True when the content is a redaction marker (with or without a reference to the protected store) instead of
        /// rendered content. Computed from <see cref="GetRenderedContent"/>: it isn't stored, so it can't be used in queries.
        /// </summary>
        public bool IsContentRedacted => GetRenderedContent()?.StartsWith(ModuleConstants.MessageContent.RedactedMarker, StringComparison.Ordinal) == true;

        /// <summary>
        /// Returns the rendered content that is kept out of the journal and delivered by a sender
        /// (email body, SMS text, a custom channel's payload).
        /// Override in a custom message kind so its content is isolated too; the default returns <c>null</c>,
        /// which means the kind has no content to isolate and the message is stored as is.
        /// </summary>
        public virtual string GetRenderedContent()
        {
            return null;
        }

        /// <summary>
        /// Sets the rendered content: the real content for delivery, or the reference marker for storage.
        /// Override together with <see cref="GetRenderedContent"/>. A kind with several content fields can
        /// serialize them into one string here.
        /// </summary>
        public virtual void SetRenderedContent(string content)
        {
        }

        #region ICloneable members

        public virtual object Clone()
        {
            var result = MemberwiseClone() as NotificationMessage;

            result.TenantIdentity = TenantIdentity?.Clone() as TenantIdentity;

            return result;
        }

        #endregion
    }
}
