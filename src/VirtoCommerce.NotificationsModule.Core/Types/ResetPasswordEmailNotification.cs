using VirtoCommerce.NotificationsModule.Core.Model;

namespace VirtoCommerce.NotificationsModule.Core.Types
{
    [SensitiveNotification]
    public class ResetPasswordEmailNotification : EmailNotification
    {
        public ResetPasswordEmailNotification() : base(nameof(ResetPasswordEmailNotification))
        {

        }

        public ResetPasswordEmailNotification(string type) : base(type)
        {
        }

        public string Url { get; set; }
    }
}
