using System;
using VirtoCommerce.NotificationsModule.Core.Model;

namespace VirtoCommerce.NotificationsModule.Core.Extensions;

/// <summary>
/// Helpers for the reference marker that replaces rendered content in the journal. They work for every message kind,
/// including custom kinds from other modules, through <see cref="NotificationMessage.GetRenderedContent"/> and
/// <see cref="NotificationMessage.SetRenderedContent"/>.
/// </summary>
public static class NotificationMessageContentExtensions
{
    /// <summary>
    /// Replaces the content with the reference to the protected store: <c>[REDACTED] content-ref:{messageId}</c>.
    /// </summary>
    public static void SetContentReference(this NotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        message.SetRenderedContent(ModuleConstants.MessageContent.CreateReference(message.Id));
    }

    /// <summary>
    /// True when the content is a redaction marker (with or without a reference) instead of rendered content.
    /// </summary>
    public static bool IsContentRedacted(this NotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return IsRedacted(message.GetRenderedContent());
    }

    /// <summary>
    /// True when the content is a reference to the protected store.
    /// </summary>
    public static bool HasContentReference(this NotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return message.GetRenderedContent()?.StartsWith(ModuleConstants.MessageContent.ReferencePrefix, StringComparison.Ordinal) == true;
    }

    public static bool IsRedacted(string content)
    {
        return content?.StartsWith(ModuleConstants.MessageContent.RedactedMarker, StringComparison.Ordinal) == true;
    }
}
