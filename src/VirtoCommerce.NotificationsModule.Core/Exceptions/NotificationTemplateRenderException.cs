using System;
using VirtoCommerce.Platform.Core.Exceptions;

namespace VirtoCommerce.NotificationsModule.Core.Exceptions
{
    /// <summary>
    /// Thrown when rendering a notification template exceeds a configured limit (time or output size).
    /// </summary>
    public class NotificationTemplateRenderException : PlatformException
    {
        public NotificationTemplateRenderException(string message)
            : base(message)
        {
        }

        public NotificationTemplateRenderException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
