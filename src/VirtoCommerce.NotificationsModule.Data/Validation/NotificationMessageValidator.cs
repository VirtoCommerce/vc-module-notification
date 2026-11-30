using FluentValidation;
using VirtoCommerce.NotificationsModule.Core.Model;

namespace VirtoCommerce.NotificationsModule.Data.Validation
{
    public class NotificationMessageValidator : AbstractValidator<NotificationMessage>
    {
        public NotificationMessageValidator()
        {
            RuleFor(m => m.NotificationType).NotEmpty();

            // Special rules for derived types
            When(model => model.GetType() == typeof(EmailNotificationMessage), () =>
            {
                // If email notification message "From" is null, then "DefaultSender" will be used
                RuleFor(m => ((EmailNotificationMessage)m).From).NotEmpty().EmailAddress().When(m => ((EmailNotificationMessage)m).From != null);
                RuleFor(m => ((EmailNotificationMessage)m).To).NotEmpty().EmailAddress();
                RuleFor(m => ((EmailNotificationMessage)m).Subject).NotEmpty();
                #pragma warning disable VC0016
                RuleFor(m => ((EmailNotificationMessage)m).Body).NotEmpty();
                #pragma warning restore VC0016
            });

            When(model => model.GetType() == typeof(SmsNotificationMessage), () =>
            {
                RuleFor(m => ((SmsNotificationMessage)m).Number).NotEmpty();
                #pragma warning disable VC0016
                RuleFor(m => ((SmsNotificationMessage)m).Message).NotEmpty();
                #pragma warning restore VC0016
            });

        }
    }
}
