using VirtoCommerce.NotificationsModule.Core.Model;

namespace VirtoCommerce.NotificationsSampleModule.Web.Types
{
    /// <summary>
    /// The rendered email carries <see cref="ActivationLink"/>, which works like a credential, so the type is marked
    /// <see cref="SensitiveNotificationAttribute"/>: its content is kept for the shorter sensitive retention period.
    /// </summary>
    [SensitiveNotification]
    public class CustomerInvitationNotification : CustomerNotificationBase, ICustomerInvitationNotification
    {
        public CustomerInvitationNotification()
            : base(nameof(CustomerInvitationNotification))
        {
        }

        public string FirstName { get; set; }

        public string OutletName { get; set; }

        public string UserName { get; set; }

        public string ActivationLink { get; set; }

        public string StorefrontUrl { get; set; }
    }
}
