using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using VirtoCommerce.AssetsModule.Core.Assets;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Data.Http;
using VirtoCommerce.NotificationsModule.Data.Services;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

public class EmailAttachmentServiceUnitTests
{
    private readonly Mock<IHttpClientFactory> _httpClientFactoryMock;
    private readonly EmailAttachmentService _emailAttachmentService;

    public EmailAttachmentServiceUnitTests()
    {
        _httpClientFactoryMock = new Mock<IHttpClientFactory>();
        // Local files are attached from the allowed folders only: the temp folder and the current directory here
        _emailAttachmentService = new EmailAttachmentService(_httpClientFactoryMock.Object,
            Options.Create(new EmailAttachmentOptions { AllowedLocalPaths = [Path.GetTempPath(), Directory.GetCurrentDirectory()] }));
    }

    [Fact]
    public async Task GetStreamAsync_LocalFile_ReturnsStream()
    {
        // Arrange
        var fileName = Path.GetTempFileName();
        var attachment = new EmailAttachment { FileName = fileName };
        var expectedContent = "Test content";
        await File.WriteAllTextAsync(attachment.FileName, expectedContent, TestContext.Current.CancellationToken);

        try
        {
            // Act
            await using var stream = await _emailAttachmentService.GetStreamAsync(attachment);
            using var reader = new StreamReader(stream);
            var content = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(expectedContent, content);
        }
        finally
        {
            // Cleanup
            File.Delete(attachment.FileName);
        }
    }

    [Fact]
    public async Task GetStreamAsync_Url_ReturnsStreamFromUrl()
    {
        // Arrange
        var attachment = new EmailAttachment { Url = "http://example.com/test.txt" };
        var expectedContent = "Test content";
        var httpMessageHandlerMock = new Mock<HttpMessageHandler>();
        httpMessageHandlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(expectedContent)
            });

        var httpClient = new HttpClient(httpMessageHandlerMock.Object);
        _httpClientFactoryMock.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(httpClient);

        // Act
        await using var stream = await _emailAttachmentService.GetStreamAsync(attachment);
        using var reader = new StreamReader(stream);
        var content = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expectedContent, content);
    }

    [Fact]
    public async Task GetStreamAsync_RelativeUrl_ReturnsStream()
    {
        // Arrange
        var fileName = Path.GetFileName(Path.GetTempFileName());
        var attachment = new EmailAttachment { Url = fileName };
        var expectedContent = "Test content";
        await File.WriteAllTextAsync(attachment.Url, expectedContent, TestContext.Current.CancellationToken);

        try
        {
            // Act
            await using var stream = await _emailAttachmentService.GetStreamAsync(attachment);
            using var reader = new StreamReader(stream);
            var content = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(expectedContent, content);
        }
        finally
        {
            // Cleanup
            File.Delete(attachment.Url);
        }
    }

    [Fact]
    public async Task GetStreamAsync_LocalFileLargerThanLimit_Throws()
    {
        var fileName = Path.GetTempFileName();
        await File.WriteAllBytesAsync(fileName, new byte[11], TestContext.Current.CancellationToken);
        var service = CreateServiceWithLimit(10);

        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetStreamAsync(new EmailAttachment { FileName = fileName }));
        }
        finally
        {
            File.Delete(fileName);
        }
    }

    [Fact]
    public async Task GetStreamAsync_UrlWithContentLengthLargerThanLimit_Throws()
    {
        SetupHttpResponse(new ByteArrayContent(new byte[11]));
        var service = CreateServiceWithLimit(10);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetStreamAsync(new EmailAttachment { Url = "http://example.com/big.bin" }));
    }

    [Fact]
    public async Task GetStreamAsync_UrlWithoutContentLengthLargerThanLimit_ThrowsWhileReading()
    {
        var content = new StreamContent(new NonSeekableStream(new byte[11]));
        SetupHttpResponse(content);
        var service = CreateServiceWithLimit(10);

        await using var stream = await service.GetStreamAsync(new EmailAttachment { Url = "http://example.com/endless.bin" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => stream.CopyToAsync(Stream.Null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetStreamAsync_UrlWithinLimit_ReturnsWholeContent()
    {
        var content = new StreamContent(new NonSeekableStream(new byte[10]));
        SetupHttpResponse(content);
        var service = CreateServiceWithLimit(10);

        await using var stream = await service.GetStreamAsync(new EmailAttachment { Url = "http://example.com/small.bin" });
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream, TestContext.Current.CancellationToken);

        Assert.Equal(10, memoryStream.Length);
    }

    [Fact]
    public async Task GetStreamAsync_LocalFile_WithoutAllowedFolders_IsRefused()
    {
        var fileName = Path.GetTempFileName();
        try
        {
            var service = new EmailAttachmentService(_httpClientFactoryMock.Object);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetStreamAsync(new EmailAttachment { FileName = fileName }));
        }
        finally
        {
            File.Delete(fileName);
        }
    }

    [Fact]
    public async Task GetStreamAsync_LocalFileOutsideTheAllowedFolders_IsRefused()
    {
        var allowedFolder = Directory.CreateTempSubdirectory().FullName;
        var outsideFile = Path.GetTempFileName();
        try
        {
            var service = new EmailAttachmentService(_httpClientFactoryMock.Object,
                Options.Create(new EmailAttachmentOptions { AllowedLocalPaths = [allowedFolder] }));

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetStreamAsync(new EmailAttachment { FileName = outsideFile }));
            // A path that starts in the allowed folder and leaves it
            var escaping = Path.Combine(allowedFolder, "..", Path.GetFileName(outsideFile));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetStreamAsync(new EmailAttachment { Url = escaping }));
            // A folder whose name only starts like the allowed one
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetStreamAsync(new EmailAttachment { Url = allowedFolder + "-other" + Path.DirectorySeparatorChar + "file.txt" }));
        }
        finally
        {
            File.Delete(outsideFile);
            Directory.Delete(allowedFolder);
        }
    }

    [Theory]
    [InlineData(@"\\server\share\file.txt")]
    [InlineData("//server/share/file.txt")]
    public async Task GetStreamAsync_NetworkPath_IsRefused(string path)
    {
        // Refused even when the network folder is listed as allowed
        var service = new EmailAttachmentService(_httpClientFactoryMock.Object,
            Options.Create(new EmailAttachmentOptions { AllowedLocalPaths = [@"\\server\share", "//server/share"] }));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetStreamAsync(new EmailAttachment { Url = path }));
    }

    [Fact]
    public async Task GetStreamAsync_AssetUrl_IsReadFromTheStorage_WithoutDownloading()
    {
        var blobStorageProvider = new Mock<IBlobStorageProvider>();
        blobStorageProvider.Setup(x => x.OpenReadAsync("https://platform.example.com/assets/files/doc.pdf")).ReturnsAsync(new MemoryStream([1, 2, 3]));
        var service = CreateServiceWithStorage(blobStorageProvider.Object);

        await using var stream = await service.GetStreamAsync(new EmailAttachment { Url = "https://platform.example.com/assets/files/doc.pdf" });
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream, TestContext.Current.CancellationToken);

        Assert.Equal([1, 2, 3], memoryStream.ToArray());
        _httpClientFactoryMock.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetStreamAsync_AssetUrlLeavingTheStorage_IsNotReadFromTheStorage()
    {
        // The dot segments are resolved first: this address is outside the storage, so it is downloaded as any other address
        var blobStorageProvider = new Mock<IBlobStorageProvider>();
        SetupHttpResponse(new StringContent("downloaded"));
        var service = CreateServiceWithStorage(blobStorageProvider.Object);

        await using var stream = await service.GetStreamAsync(new EmailAttachment { Url = "https://platform.example.com/assets/../appsettings.json" });

        blobStorageProvider.Verify(x => x.OpenReadAsync(It.IsAny<string>()), Times.Never);
        _httpClientFactoryMock.Verify(x => x.CreateClient(AttachmentHttpClient.Name), Times.Once);
    }

    [Fact]
    public async Task GetStreamAsync_Url_IsDownloadedWithThePublicAddressClient()
    {
        SetupHttpResponse(new StringContent("content"));

        await using var stream = await _emailAttachmentService.GetStreamAsync(new EmailAttachment { Url = "https://example.com/file.txt" });

        _httpClientFactoryMock.Verify(x => x.CreateClient(AttachmentHttpClient.Name), Times.Once);
    }

    private EmailAttachmentService CreateServiceWithStorage(IBlobStorageProvider blobStorageProvider)
    {
        var blobUrlResolver = new Mock<IBlobUrlResolver>();
        blobUrlResolver.Setup(x => x.GetAbsoluteUrl("/")).Returns("https://platform.example.com/assets/");

        return new EmailAttachmentService(_httpClientFactoryMock.Object, Options.Create(new EmailAttachmentOptions()), blobStorageProvider, blobUrlResolver.Object);
    }

    private EmailAttachmentService CreateServiceWithLimit(long maxSize)
    {
        return new EmailAttachmentService(_httpClientFactoryMock.Object,
            Options.Create(new EmailAttachmentOptions { MaxSize = maxSize, AllowedLocalPaths = [Path.GetTempPath()] }));
    }

    private void SetupHttpResponse(HttpContent content)
    {
        var httpMessageHandlerMock = new Mock<HttpMessageHandler>();
        httpMessageHandlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage { StatusCode = HttpStatusCode.OK, Content = content });
        _httpClientFactoryMock.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(new HttpClient(httpMessageHandlerMock.Object));
    }

    // A response body of unknown length, as sent with chunked transfer encoding
    private sealed class NonSeekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();
    }
}
