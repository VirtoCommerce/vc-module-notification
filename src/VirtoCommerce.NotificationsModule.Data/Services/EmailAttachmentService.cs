using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.NotificationsModule.Data.Services;

public class EmailAttachmentService(IHttpClientFactory httpClientFactory, IOptions<EmailAttachmentOptions> options) : IEmailAttachmentService
{
    public EmailAttachmentService(IHttpClientFactory httpClientFactory)
        : this(httpClientFactory, Options.Create(new EmailAttachmentOptions()))
    {
    }

    public async Task<Stream> GetStreamAsync(EmailAttachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);

        var maxSize = options.Value.MaxSize > 0 ? options.Value.MaxSize : long.MaxValue;

        if (!string.IsNullOrEmpty(attachment.Url) &&
            Uri.TryCreate(attachment.Url, UriKind.Absolute, out var uri) &&
            IsHttpScheme(uri.Scheme))
        {
            // Absolute Http URL: Download file from uri
            var httpClient = httpClientFactory.CreateClient();
            var response = await httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            var contentLength = response.Content.Headers.ContentLength;
            if (contentLength > maxSize)
            {
                response.Dispose();
                throw TooLarge(attachment, maxSize);
            }

            return new SizeLimitedStream(await response.Content.ReadAsStreamAsync(), maxSize, () => TooLarge(attachment, maxSize));
        }

        // Local file: Open file stream
        var filePath = attachment.Url.EmptyToNull() ?? attachment.FileName;
        var fileStream = File.OpenRead(filePath);

        if (fileStream.CanSeek && fileStream.Length > maxSize)
        {
            await fileStream.DisposeAsync();
            throw TooLarge(attachment, maxSize);
        }

        return new SizeLimitedStream(fileStream, maxSize, () => TooLarge(attachment, maxSize));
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
