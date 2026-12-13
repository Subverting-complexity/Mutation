namespace CognitiveSupport;

/// <summary>
/// An HTTP handler that can switch to a brand-new inner handler, and so to brand-new
/// connections, without the clients that use it noticing (issue #471).
/// <para>
/// <b>Why not just a short connection lifetime.</b> A pooled connection opened before a
/// network drop can look alive afterwards: requests sent on it get no answer and wait for
/// the caller's timeout. A short <c>PooledConnectionLifetime</c> retires such a connection
/// only once its time is up, and <see cref="SocketsHttpHandler"/> has no way to empty its
/// pool on demand. Swapping the whole inner handler when Windows reports a network change
/// does that: the next request opens a fresh connection on the new network.
/// </para>
/// <para>
/// <b>Why the old handler is disposed late.</b> Disposing it at once would kill every
/// request still running on it. A network change is not always a drop — a VPN or a virtual
/// adapter coming up raises the same signal — so a long transcription on a healthy
/// connection must be allowed to finish. The old handler is disposed after
/// <c>retireAfter</c>, which is longer than any request the app makes.
/// </para>
/// </summary>
public sealed class RenewingHttpHandler : HttpMessageHandler
{
	private readonly Func<HttpMessageHandler> _createInner;
	private readonly TimeSpan _retireAfter;
	private readonly TimeProvider _timeProvider;
	private readonly object _gate = new();
	private HttpMessageInvoker _current;
	private bool _disposed;

	public RenewingHttpHandler(Func<HttpMessageHandler> createInner, TimeSpan retireAfter, TimeProvider timeProvider)
	{
		_createInner = createInner ?? throw new ArgumentNullException(nameof(createInner));
		_retireAfter = retireAfter;
		_timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
		_current = new HttpMessageInvoker(createInner(), disposeHandler: true);
	}

	/// <summary>
	/// Sends every later request through a new inner handler. The old one keeps serving the
	/// requests already running on it, and is disposed after the retire delay.
	/// </summary>
	public void Renew()
	{
		HttpMessageInvoker old;
		lock (_gate)
		{
			if (_disposed)
				return;
			old = _current;
			Volatile.Write(ref _current, new HttpMessageInvoker(_createInner(), disposeHandler: true));
		}
		_ = RetireLaterAsync(old);
	}

	private async Task RetireLaterAsync(HttpMessageInvoker old)
	{
		try
		{
			await Task.Delay(_retireAfter, _timeProvider).ConfigureAwait(false);
		}
		finally
		{
			old.Dispose();
		}
	}

	protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
		Volatile.Read(ref _current).SendAsync(request, cancellationToken);

	protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
		Volatile.Read(ref _current).Send(request, cancellationToken);

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			lock (_gate)
			{
				if (!_disposed)
				{
					_disposed = true;
					_current.Dispose();
				}
			}
		}
		base.Dispose(disposing);
	}
}
