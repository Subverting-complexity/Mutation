using System.Net.Http;
using System.Net.NetworkInformation;

namespace CognitiveSupport;

/// <summary>
/// The one HTTP connection setup the app's services share: OpenAI, Anthropic, Microsoft
/// speech and Azure OCR (issue #471). Deepgram cannot use it, because its library builds
/// its own HTTP clients internally and offers no way to supply a handler.
/// <para>
/// It recovers from a network drop on its own, without a restart of the app, in three ways:
/// </para>
/// <list type="bullet">
/// <item>IPv6 and IPv4 are raced on every new connection (<see cref="FastFallbackSocketConnector"/>),
/// so a stale IPv6 route left behind by a reconnect cannot stall a request.</item>
/// <item>When Windows reports a network address change, every pooled connection is dropped
/// by switching to a new inner handler (<see cref="RenewingHttpHandler"/>), one second after
/// the last change in a burst.</item>
/// <item>No connection is reused for longer than two minutes, which covers a change Windows
/// does not report.</item>
/// </list>
/// </summary>
public static class SharedHttp
{
	/// <summary>Longer than any one request the app makes, so a renewal never cuts one off.</summary>
	private static readonly TimeSpan RetireAfter = TimeSpan.FromMinutes(10);

	/// <summary>
	/// A reconnect raises several address changes in a row. Renewing once, this long after
	/// the last of them, opens new connections on the settled network rather than on one
	/// that is still changing, and saves a handler and a TLS handshake per extra signal.
	/// </summary>
	private static readonly TimeSpan SettleDelay = TimeSpan.FromSeconds(1);

	private static readonly Lazy<RenewingHttpHandler> Shared = new(CreateShared);

	/// <summary>
	/// A new client over the shared handler. Disposing the client leaves the handler alone.
	/// <para>
	/// Its own timeout is off. Every service gives each attempt its own deadline, and the
	/// SDKs that take a client expect it that way; HttpClient's default 100 seconds would
	/// silently cap the longer escalating deadlines.
	/// </para>
	/// </summary>
	public static HttpClient CreateClient() =>
		new(Shared.Value, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };

	/// <summary>The inner handler each renewal starts from. Public so a test can check its settings.</summary>
	public static SocketsHttpHandler CreateSocketsHandler() => new()
	{
		ConnectCallback = FastFallbackSocketConnector.ConnectAsync,
		PooledConnectionLifetime = TimeSpan.FromMinutes(2),
		PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1),
		// The services are separate accounts on separate hosts; none of them uses cookies,
		// and one shared handler must not carry one service's cookies into another's requests.
		UseCookies = false,
		// None of these APIs redirects. If one ever did, .NET would carry the API key header
		// (x-api-key, Ocp-Apim-Subscription-Key) to the new address, because it only strips
		// Authorization. Azure's own default transport turns redirects off for that reason.
		AllowAutoRedirect = false,
	};

	private static RenewingHttpHandler CreateShared()
	{
		var handler = new RenewingHttpHandler(CreateSocketsHandler, RetireAfter, TimeProvider.System);
		// Lives as long as the process, like the handler; each signal pushes the renewal back.
		var settle = new Timer(_ => handler.Renew(), null, Timeout.Infinite, Timeout.Infinite);
		NetworkChange.NetworkAddressChanged += (_, _) => settle.Change(SettleDelay, Timeout.InfiniteTimeSpan);
		return handler;
	}
}
