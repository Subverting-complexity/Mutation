using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using CognitiveSupport;

namespace Mutation.Tests;

/// <summary>
/// Issue #471, end to end on this machine only: the shared handler's connect callback, DNS
/// lookup and stream hand-off carry a real request. The server listens on IPv4 alone and is
/// reached as "localhost", which usually resolves to IPv6 first, so the refused IPv6 connect
/// is skipped. That is the fail-fast path only; a plain sequential connect would pass it too.
/// The hang path that caused the bug is covered by <see cref="FastFallbackConnectTests"/>.
/// </summary>
public class FastFallbackSocketConnectorTests
{
	[Fact]
	public async Task LocalhostServerOnIPv4Only_IsReachedThroughTheSharedHandler()
	{
		var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		try
		{
			int port = ((IPEndPoint)listener.LocalEndpoint).Port;
			Task server = ServeOneAsync(listener);

			using var client = new HttpClient(SharedHttp.CreateSocketsHandler()) { Timeout = TimeSpan.FromSeconds(30) };
			string body = await client.GetStringAsync($"http://localhost:{port}/");

			Assert.Equal("ok", body);
			await server.WaitAsync(TimeSpan.FromSeconds(10));
		}
		finally
		{
			listener.Stop();
		}
	}

	private static async Task ServeOneAsync(TcpListener listener)
	{
		using TcpClient connection = await listener.AcceptTcpClientAsync();
		NetworkStream stream = connection.GetStream();
		var buffer = new byte[4096];
		var request = new StringBuilder();
		while (!request.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
		{
			int read = await stream.ReadAsync(buffer);
			if (read == 0)
				return;
			request.Append(Encoding.ASCII.GetString(buffer, 0, read));
		}
		byte[] reply = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok");
		await stream.WriteAsync(reply);
	}
}
