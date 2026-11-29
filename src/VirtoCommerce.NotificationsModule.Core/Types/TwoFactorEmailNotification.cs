using VirtoCommerce.NotificationsModule.Core.Model;

namespace VirtoCommerce.Notifications.Core.Types
{
    [SensitiveNotification]
    public class TwoFactorEmailNotification : EmailNotification
    {
        public TwoFactorEmailNotification() : base(nameof(TwoFactorEmailNotification))
        {

        }

        public TwoFactorEmailNotification(string type) : base(type)
        {
        }

        public string Token { get; set; }
    }
}
