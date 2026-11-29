using System.Collections.Generic;
using System.Threading.Tasks;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;

namespace VirtoCommerce.NotificationsSampleModule.Web.Models
{
    public abstract class TwitterNotification : Notification
    {
        protected TwitterNotification(string type) : base(type)
        {
            Templates = new List<NotificationTemplate>();
        }

        public string Post { get; set; }
        public override string Kind => nameof(TwitterNotification);

        public override async Task ToMessageAsync(NotificationMessage message, INotificationTemplateRenderer render)
        {
            await base.ToMessageAsync(message, render);

            if (message is TwitterNotificationMessage twitterMessage)
            {
                twitterMessage.Post = Post;
            }
        }

        public override void SetFromToMembers(string from, string to)
        {
        }
    }
}
