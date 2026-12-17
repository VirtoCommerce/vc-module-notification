using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Data.Http;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

/// <summary>
/// Attachments are downloaded from public addresses only, unless the host is in the allow-list of internal hosts.
/// </summary>
public class AttachmentHttpClientTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.5")]
    [InlineData("172.16.0.1")]
    [InlineData("192.168.1.1")]
    [InlineData("169.254.169.254")]
    [InlineData("168.63.129.16")]
    [InlineData("100.64.0.1")]
    [InlineData("::1")]
    [InlineData("fd00::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("64:ff9b::a83f:8110")]
    public void IsPublicAddress_InternalOrReservedAddress_ReturnsFalse(string address)
    {
        Assert.False(AttachmentHttpClient.IsPublicAddress(IPAddress.Parse(address)));
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("2606:4700:4700::1111")]
    public void IsPublicAddress_PublicAddress_ReturnsTrue(string address)
    {
        Assert.True(AttachmentHttpClient.IsPublicAddress(IPAddress.Parse(address)));
    }

    [Fact]
    public async Task Get_FromLoopback_IsRefused()
    {
        using var server = new LocalServer();

        await Assert.ThrowsAnyAsync<HttpRequestException>(() => CreateClient().GetAsync(server.Url, TestContext.Current.CancellationToken));
        Assert.False(server.WasCalled);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("LOCALHOST")]
    public async Task Get_FromAllowedInternalHost_IsDownloaded(string allowedHost)
    {
        using var server = new LocalServer();
        var url = allowedHost == "127.0.0.1" ? server.Url : server.Url.Replace("127.0.0.1", "localhost");

        var response = await CreateClient(allowedHost).GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static HttpClient CreateClient(params string[] allowedInternalHosts)
    {
        var services = new ServiceCollection();
        services.Configure<EmailAttachmentOptions>(x => x.AllowedInternalHosts = allowedInternalHosts);
        AttachmentHttpClient.Register(services);

        return services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>().CreateClient(AttachmentHttpClient.Name);
    }

    /// <summary>
    /// A one-request HTTP server on the loopback address.
    /// </summary>
    private sealed class LocalServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

        public LocalServer()
        {
            _listener.Start();
            _ = AnswerAsync();
        }

        public bool WasCalled { get; private set; }

        public string Url => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/file.txt";

        private async Task AnswerAsync()
        {
            try
            {
                using var socket = await _listener.AcceptSocketAsync();
                WasCalled = true;
                var buffer = new byte[4096];
                await socket.ReceiveAsync(buffer, SocketFlags.None);
                await socket.SendAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok"), SocketFlags.None);
            }
            catch (ObjectDisposedException)
            {
                // the listener stopped before a request came
            }
            catch (SocketException)
            {
                // the listener stopped before a request came
            }
        }

        public void Dispose()
        {
            _listener.Stop();
            _listener.Dispose();
        }
    }
}
