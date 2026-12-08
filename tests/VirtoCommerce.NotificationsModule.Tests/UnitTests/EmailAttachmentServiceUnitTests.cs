using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using VirtoCommerce.NotificationsModule.Core.Model;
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
        _emailAttachmentService = new EmailAttachmentService(_httpClientFactoryMock.Object);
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

    private EmailAttachmentService CreateServiceWithLimit(long maxSize)
    {
        return new EmailAttachmentService(_httpClientFactoryMock.Object, Options.Create(new EmailAttachmentOptions { MaxSize = maxSize }));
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
