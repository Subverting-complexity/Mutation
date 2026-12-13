using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace CognitiveSupport;

/// <summary>
/// The <see cref="SocketsHttpHandler.ConnectCallback"/> the app's shared HTTP handler uses:
/// it looks the host up and opens the TCP connection through
/// <see cref="FastFallbackConnect"/>, so IPv6 and IPv4 are raced rather than tried one after
/// the other (issue #471). Everything after the TCP connect — TLS, HTTP/2, the proxy — is
/// left to <see cref="SocketsHttpHandler"/> exactly as before.
/// </summary>
public static class FastFallbackSocketConnector
{
	public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
	{
		DnsEndPoint endPoint = context.DnsEndPoint;
		IPAddress[] addresses = IPAddress.TryParse(endPoint.Host, out IPAddress? literal)
			? [literal]
			: await Dns.GetHostAddressesAsync(endPoint.Host, cancellationToken).ConfigureAwait(false);

		Socket socket = await FastFallbackConnect.RaceAsync(
			FastFallbackConnect.InterleaveByFamily(addresses),
			(address, token) => ConnectSocketAsync(address, endPoint.Port, token),
			loser => loser.Dispose(),
			FastFallbackConnect.DefaultAttemptDelay,
			TimeProvider.System,
			cancellationToken).ConfigureAwait(false);

		return new NetworkStream(socket, ownsSocket: true);
	}

	private static async Task<Socket> ConnectSocketAsync(IPAddress address, int port, CancellationToken cancellationToken)
	{
		// NoDelay matches what SocketsHttpHandler sets on the sockets it opens itself.
		var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
		try
		{
			await socket.ConnectAsync(new IPEndPoint(address, port), cancellationToken).ConfigureAwait(false);
			return socket;
		}
		catch
		{
			socket.Dispose();
			throw;
		}
	}
}
