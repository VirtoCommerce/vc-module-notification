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

    /// <summary>
    /// Folders that local file attachments may be read from. A relative folder is relative to the platform's current directory.
    /// Empty (the default): local files are not attached.
    /// </summary>
    public string[] AllowedLocalPaths { get; set; } = [];

    /// <summary>
    /// Internal hosts (host names or IP addresses) that attachments may be downloaded from. Any other host must resolve
    /// to a public address. Attachments in the platform's asset storage are read from the storage, not downloaded.
    /// </summary>
    public string[] AllowedInternalHosts { get; set; } = [];
}
