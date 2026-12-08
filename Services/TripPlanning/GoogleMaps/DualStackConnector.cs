using System.Net;
using System.Net.Sockets;

namespace Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

/// <summary>
/// Connection fallback for the Google Maps HTTP client. The default connector tries every
/// resolved address in DNS order and waits for the operating system's connect timeout on each.
/// On a network where one address family is unreachable (for example IPv6 that is routed but
/// black-holed) that consumed the whole 20 s request budget, so routing reported Unavailable
/// although Google was healthy. This connector alternates address families and gives each
/// address a short attempt window, so a dead family costs seconds, not the request.
/// It never changes where or how the request is sent: TLS, certificate validation, headers and
/// the API key are handled by the HTTP stack on top of the stream returned here.
/// </summary>
public static class DualStackConnector
{
    /// <summary>Per-address connect window. Google answers a healthy connect in well under a second.</summary>
    public static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Callback for <see cref="SocketsHttpHandler.ConnectCallback"/>.</summary>
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken, bool ipv4Only = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        var family = ipv4Only ? AddressFamily.InterNetwork : AddressFamily.Unspecified;
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, family, cancellationToken);
        return await ConnectToAnyAsync(addresses, context.DnsEndPoint.Port, AttemptTimeout, cancellationToken);
    }

    /// <summary>
    /// Tries the addresses with alternating families, each within <paramref name="attemptTimeout"/>.
    /// Caller cancellation is propagated unchanged; if every address fails, an <see cref="IOException"/>
    /// carrying the last failure is thrown (the HTTP stack surfaces it as an HttpRequestException).
    /// </summary>
    public static async ValueTask<Stream> ConnectToAnyAsync(
        IReadOnlyList<IPAddress> addresses, int port, TimeSpan attemptTimeout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        if (addresses.Count == 0) throw new IOException("The host name did not resolve to any address.");

        Exception? last = null;
        foreach (var address in Interleave(addresses))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Socket? socket = null;
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            attempt.CancelAfter(attemptTimeout);
            try
            {
                // Creating the socket can itself fail (for example no IPv6 stack): try the next address.
                socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                await socket.ConnectAsync(new IPEndPoint(address, port), attempt.Token);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                socket?.Dispose();
                last = new TimeoutException("Connect attempt timed out.");
            }
            catch (SocketException exception)
            {
                socket?.Dispose();
                last = exception;
            }
            catch
            {
                socket?.Dispose();
                throw;
            }
        }

        throw new IOException("Unable to connect to any resolved address.", last);
    }

    /// <summary>First-returned family first, then the other family, alternating (RFC 8305 ordering).</summary>
    private static IEnumerable<IPAddress> Interleave(IReadOnlyList<IPAddress> addresses)
    {
        var first = addresses[0].AddressFamily;
        var preferred = addresses.Where(a => a.AddressFamily == first).ToList();
        var other = addresses.Where(a => a.AddressFamily != first).ToList();
        for (var i = 0; i < Math.Max(preferred.Count, other.Count); i++)
        {
            if (i < preferred.Count) yield return preferred[i];
            if (i < other.Count) yield return other[i];
        }
    }
}
