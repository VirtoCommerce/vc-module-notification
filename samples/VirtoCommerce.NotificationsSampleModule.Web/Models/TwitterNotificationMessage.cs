using VirtoCommerce.NotificationsModule.Core.Model;

namespace VirtoCommerce.NotificationsSampleModule.Web.Models
{
    /// <summary>
    /// Message of a custom channel. Overriding <see cref="GetRenderedContent"/> and <see cref="SetRenderedContent"/>
    /// opts the channel into content isolation: the post is kept out of the journal, encrypted, until it is delivered,
    /// and the journal shows a "[REDACTED] content-ref:{id}" marker instead.
    /// </summary>
    public class TwitterNotificationMessage : NotificationMessage
    {
        public override string Kind => nameof(TwitterNotification);

        /// <summary>
        /// Rendered text of the post. Holds the reference marker whenever the message is stored or read from the journal.
        /// </summary>
        public string Post { get; set; }

        public override string GetRenderedContent()
        {
            return Post;
        }

        public override void SetRenderedContent(string content)
        {
            Post = content;
        }
    }
}
