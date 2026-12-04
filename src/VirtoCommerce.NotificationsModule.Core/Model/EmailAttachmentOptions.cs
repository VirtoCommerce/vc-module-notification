namespace VirtoCommerce.NotificationsModule.Core.Model;

/// <summary>
/// Limits for e-mail attachments, bound to the <c>Notifications:Attachments</c> configuration section.
/// </summary>
public class EmailAttachmentOptions
{
    public const long DefaultMaxSize = 20 * 1024 * 1024;

    /// <summary>
    /// Maximum size of one attachment in bytes. A larger attachment fails the send.
    /// </summary>
    public long MaxSize { get; set; } = DefaultMaxSize;
}
