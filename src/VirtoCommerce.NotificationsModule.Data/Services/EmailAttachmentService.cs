using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using VirtoCommerce.AssetsModule.Core.Assets;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Data.Http;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.NotificationsModule.Data.Services;

/// <summary>
/// Reads an e-mail attachment: from the platform's asset storage, from a public web address (or an allowed internal host),
/// or from a local file in an allowed folder.
/// </summary>
public class EmailAttachmentService : IEmailAttachmentService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<EmailAttachmentOptions> _options;
    private readonly IBlobStorageProvider _blobStorageProvider;
    private readonly IBlobUrlResolver _blobUrlResolver;

    public EmailAttachmentService(IHttpClientFactory httpClientFactory)
        : this(httpClientFactory, Options.Create(new EmailAttachmentOptions()))
    {
    }

    public EmailAttachmentService(IHttpClientFactory httpClientFactory, IOptions<EmailAttachmentOptions> options)
        : this(httpClientFactory, options, blobStorageProvider: null, blobUrlResolver: null)
    {
    }

    public EmailAttachmentService(
        IHttpClientFactory httpClientFactory,
        IOptions<EmailAttachmentOptions> options,
        IBlobStorageProvider blobStorageProvider,
        IBlobUrlResolver blobUrlResolver)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _blobStorageProvider = blobStorageProvider;
        _blobUrlResolver = blobUrlResolver;
    }

    public async Task<Stream> GetStreamAsync(EmailAttachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);

        var maxSize = _options.Value.MaxSize > 0 ? _options.Value.MaxSize : long.MaxValue;

        if (!string.IsNullOrEmpty(attachment.Url) &&
            Uri.TryCreate(attachment.Url, UriKind.Absolute, out var uri) &&
            IsHttpScheme(uri.Scheme))
        {
            return IsAssetUrl(uri)
                ? await OpenAssetAsync(attachment, uri, maxSize)
                : await DownloadAsync(attachment, uri, maxSize);
        }

        return await OpenLocalFileAsync(attachment, maxSize);
    }

    // An asset of the platform: read from the storage, with the dot segments of the path resolved
    private async Task<Stream> OpenAssetAsync(EmailAttachment attachment, Uri uri, long maxSize)
    {
        var assetStream = await _blobStorageProvider.OpenReadAsync(uri.AbsoluteUri);

        return new SizeLimitedStream(assetStream, maxSize, () => TooLarge(attachment, maxSize));
    }

    // Absolute Http URL: Download file from uri
    private async Task<Stream> DownloadAsync(EmailAttachment attachment, Uri uri, long maxSize)
    {
        var httpClient = _httpClientFactory.CreateClient(AttachmentHttpClient.Name);
        var response = await httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength > maxSize)
        {
            response.Dispose();
            throw TooLarge(attachment, maxSize);
        }

        return new SizeLimitedStream(await response.Content.ReadAsStreamAsync(), maxSize, () => TooLarge(attachment, maxSize));
    }

    // Local file: Open file stream from an allowed folder
    private async Task<Stream> OpenLocalFileAsync(EmailAttachment attachment, long maxSize)
    {
        var filePath = GetAllowedLocalPath(attachment.Url.EmptyToNull() ?? attachment.FileName)
            ?? throw new InvalidOperationException($"Attachment '{attachment.FileName}' is not in an allowed location.");
        var fileStream = File.OpenRead(filePath);

        if (fileStream.CanSeek && fileStream.Length > maxSize)
        {
            await fileStream.DisposeAsync();
            throw TooLarge(attachment, maxSize);
        }

        return new SizeLimitedStream(fileStream, maxSize, () => TooLarge(attachment, maxSize));
    }

    /// <summary>
    /// Whether the address is in the platform's asset storage, after its dot segments are resolved.
    /// </summary>
    protected virtual bool IsAssetUrl(Uri uri)
    {
        if (_blobStorageProvider == null || _blobUrlResolver == null)
        {
            return false;
        }

        var baseUrl = _blobUrlResolver.GetAbsoluteUrl("/");

        return !string.IsNullOrEmpty(baseUrl) &&
               Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) &&
               baseUri.IsBaseOf(uri);
    }

    /// <summary>
    /// The full path of a local file when it is in one of <see cref="EmailAttachmentOptions.AllowedLocalPaths"/>; otherwise null.
    /// Network (UNC) paths are not allowed.
    /// </summary>
    protected virtual string GetAllowedLocalPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || IsNetworkPath(path))
        {
            return null;
        }

        var fullPath = Path.GetFullPath(path);
        if (IsNetworkPath(fullPath))
        {
            return null;
        }

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return (_options.Value.AllowedLocalPaths ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => Path.TrimEndingDirectorySeparator(Path.GetFullPath(x)) + Path.DirectorySeparatorChar)
            .Any(root => fullPath.StartsWith(root, comparison))
            ? fullPath
            : null;
    }

    private static bool IsNetworkPath(string path)
    {
        return path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal);
    }

    private static bool IsHttpScheme(string scheme)
    {
        return scheme.EqualsIgnoreCase("https") ||
               scheme.EqualsIgnoreCase("http");
    }

    private static InvalidOperationException TooLarge(EmailAttachment attachment, long maxSize)
    {
        return new InvalidOperationException($"Attachment '{attachment.FileName}' is larger than the allowed {maxSize} bytes.");
    }
}
