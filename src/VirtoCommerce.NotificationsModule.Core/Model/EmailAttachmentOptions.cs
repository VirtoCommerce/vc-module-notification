namespace VirtoCommerce.NotificationsModule.Core.Model;

/// <summary>
/// Limits for e-mail attachments, bound to the <c>Notifications:Attachments</c> configuration section.
/// </summary>
public class EmailAttachmentOptions
{
    public const long DefaultMaxSize = 20_971_520;

    /// <summary>
    /// Maximum size of one attachment in bytes. A larger attachment fails the send. 0 turns the limit off.
    /// </summary>
    public long MaxSize { get; set; } = DefaultMaxSize;
}
