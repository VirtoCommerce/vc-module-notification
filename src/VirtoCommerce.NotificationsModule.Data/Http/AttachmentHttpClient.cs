using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.Platform.Security.Extensions;

namespace VirtoCommerce.NotificationsModule.Data.Http;

/// <summary>
/// The http client that downloads e-mail attachments. It connects to public addresses only, checked on the address actually
/// dialed, so redirects and host names that resolve to internal addresses are refused too. Hosts listed in
/// <see cref="EmailAttachmentOptions.AllowedInternalHosts"/> are downloaded from whatever their address.
/// </summary>
/// <remarks>
/// No proxy: the dialed address would then be the proxy's.
/// </remarks>
public static class AttachmentHttpClient
{
    public const string Name = "NotificationAttachments";

    // The platform's check, IPAddressExtensions.IsPublic, plus two ranges checked here as well: the Azure WireServer
    // and the SIIT range.
    private static readonly IPNetwork _azureWireServer = IPNetwork.Parse("168.63.129.16/32");
    private static readonly IPNetwork _siitNetwork = IPNetwork.Parse("::ffff:0:0:0/96");

    // IPv6 networks that carry an IPv4 address
    private static readonly IPNetwork _nat64Network = IPNetwork.Parse("64:ff9b::/96");
    private static readonly IPNetwork _6to4Network = IPNetwork.Parse("2002::/16");

    private const int IPv4AddressLength = 4;
    // A 6to4 address is 2002:AABB:CCDD::/48: the IPv4 address follows the two-byte prefix.
    private const int SixToFourIPv4Offset = 2;

    public static bool IsPublicAddress(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        return address.IsPublic()
               && !_siitNetwork.Contains(address)
               && !GetIPv4Forms(address).Any(_azureWireServer.Contains);
    }

    public static void Register(IServiceCollection services)
    {
        services
            .AddHttpClient(Name)
            .ConfigurePrimaryHttpMessageHandler(provider =>
            {
                var options = provider.GetRequiredService<IOptions<EmailAttachmentOptions>>().Value;
                var allowedHosts = (options.AllowedInternalHosts ?? [])
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(NormalizeHost)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                return new SocketsHttpHandler
                {
                    UseProxy = false,
                    ConnectCallback = (context, cancellationToken) => ConnectAsync(context, allowedHosts, cancellationToken),
                };
            });
    }

    // An IPv6 address literal comes with brackets in a URL ("[::1]") and may be configured without them
    private static string NormalizeHost(string host)
    {
        return host.Trim().TrimStart('[').TrimEnd(']');
    }

    // The address itself and the IPv4 address it carries, if any
    private static IEnumerable<IPAddress> GetIPv4Forms(IPAddress address)
    {
        yield return address;

        if (address.IsIPv4MappedToIPv6)
        {
            yield return address.MapToIPv4();
        }
        else if (_nat64Network.Contains(address))
        {
            yield return new IPAddress(address.GetAddressBytes()[^IPv4AddressLength..]);
        }
        else if (_6to4Network.Contains(address))
        {
            yield return new IPAddress(address.GetAddressBytes()[SixToFourIPv4Offset..(SixToFourIPv4Offset + IPv4AddressLength)]);
        }
    }

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, HashSet<string> allowedHosts, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        var allowedAddresses = allowedHosts.Contains(NormalizeHost(host)) ? addresses : addresses.Where(IsPublicAddress).ToArray();
        if (allowedAddresses.Length == 0)
        {
            throw new IOException($"Host '{host}' is not a public address. Attachments are downloaded from public hosts and from the allowed internal hosts only.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(allowedAddresses, context.DnsEndPoint.Port, cancellationToken);

            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
