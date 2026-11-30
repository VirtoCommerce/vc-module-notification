using System;

namespace VirtoCommerce.NotificationsModule.Core.Model;

/// <summary>
/// Marks a notification type whose rendered content carries a secret: a password-reset or verification link,
/// a sign-in or OTP code, an invitation link. Its content is kept for the shorter
/// <c>Notifications.Content.SensitiveRetention</c> period instead of <c>Notifications.Content.Retention</c>.
/// Inherited, so derived and overriding types stay sensitive. Types without the attribute can still be added
/// to the <c>Notifications.Content.SensitiveTypes</c> setting.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class SensitiveNotificationAttribute : Attribute
{
}
