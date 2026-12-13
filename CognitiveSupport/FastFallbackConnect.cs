using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;

namespace CognitiveSupport;

/// <summary>
/// Races connection attempts across a host's addresses the way browsers do (RFC 8305,
/// "Happy Eyeballs"), so one dead address family cannot stall a request the other would
/// have answered at once.
/// <para>
/// <b>Why this exists (issue #471).</b> .NET's own connect tries a host's addresses one
/// after another, IPv6 first, and Windows waits about 21 seconds before it gives up on a
/// connect that gets no answer. After a fibre reconnect Windows can keep a stale IPv6
/// address and route for a while: every IPv6 connect then hangs, while IPv4 works. The
/// dictation timeout is 10 seconds by default, so each attempt was cancelled while still
/// waiting on IPv6 and IPv4 was never tried. Browsers race the two and so recovered at
/// once, which is why only this app looked broken.
/// </para>
/// <para>
/// The race starts the first address. If that has not connected within
/// <c>attemptDelay</c>, it starts the next one as well, and so on; a failure starts the
/// next one at once. The first attempt to connect wins and every other one is cancelled,
/// and any that connect anyway are discarded.
/// </para>
/// </summary>
public static class FastFallbackConnect
{
	/// <summary>The head start each attempt gets before the next one starts. RFC 8305 recommends 250 ms.</summary>
	public static readonly TimeSpan DefaultAttemptDelay = TimeSpan.FromMilliseconds(250);

	/// <summary>
	/// Orders addresses so the two families alternate, starting with the family of the first
	/// address. Windows already sorts by preference, so the first address keeps its place;
	/// alternating makes sure the second attempt is the other family, which is the one that
	/// rescues the request when a whole family is dead.
	/// </summary>
	public static IReadOnlyList<IPAddress> InterleaveByFamily(IReadOnlyList<IPAddress> addresses)
	{
		if (addresses.Count == 0)
			return Array.Empty<IPAddress>();

		AddressFamily firstFamily = addresses[0].AddressFamily;
		var preferred = new Queue<IPAddress>(addresses.Where(a => a.AddressFamily == firstFamily));
		var other = new Queue<IPAddress>(addresses.Where(a => a.AddressFamily != firstFamily));
		var ordered = new List<IPAddress>(addresses.Count);
		while (preferred.Count > 0 || other.Count > 0)
		{
			if (preferred.Count > 0)
				ordered.Add(preferred.Dequeue());
			if (other.Count > 0)
				ordered.Add(other.Dequeue());
		}
		return ordered;
	}

	/// <summary>
	/// Runs <paramref name="attempt"/> against <paramref name="addresses"/> in order, staggered
	/// by <paramref name="attemptDelay"/>, and returns the first connection made.
	/// </summary>
	/// <param name="discard">Closes a connection that lost the race but connected anyway.</param>
	/// <exception cref="SocketException">There were no addresses to try.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled first.</exception>
	/// <remarks>
	/// When every attempt fails, a single failure is rethrown as it is, and several are thrown
	/// together as an <see cref="AggregateException"/>. When attempts hang rather than fail,
	/// the race waits as long as the caller lets it: the caller's own deadline is the only
	/// timeout, as it was before.
	/// </remarks>
	public static async Task<T> RaceAsync<T>(
		IReadOnlyList<IPAddress> addresses,
		Func<IPAddress, CancellationToken, Task<T>> attempt,
		Action<T> discard,
		TimeSpan attemptDelay,
		TimeProvider timeProvider,
		CancellationToken cancellationToken)
	{
		if (addresses.Count == 0)
			throw new SocketException((int)SocketError.HostNotFound);

		using var raceCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		var pending = new List<Task<T>>();
		var failures = new List<Exception>();
		int next = 0;

		void StartNext()
		{
			IPAddress address = addresses[next++];
			try
			{
				pending.Add(attempt(address, raceCts.Token));
			}
			catch (Exception ex)
			{
				pending.Add(Task.FromException<T>(ex));
			}
		}

		try
		{
			StartNext();
			while (pending.Count > 0)
			{
				// The head-start timer only matters while there is another address to start.
				Task timer = next < addresses.Count
					? Task.Delay(attemptDelay, timeProvider, raceCts.Token)
					: Task.Delay(Timeout.InfiniteTimeSpan, raceCts.Token);

				Task finished = await Task.WhenAny(pending.Cast<Task>().Append(timer)).ConfigureAwait(false);
				cancellationToken.ThrowIfCancellationRequested();

				if (finished == timer)
				{
					StartNext();
					continue;
				}

				var done = (Task<T>)finished;
				pending.Remove(done);
				if (done.IsCompletedSuccessfully)
					return done.Result;

				failures.Add(done.Exception?.InnerException ?? new OperationCanceledException());
				if (next < addresses.Count)
					StartNext();
			}
		}
		finally
		{
			// Stops the losers and the timer. A loser that connects before it sees the
			// cancellation is closed here, so a socket is never left open behind the winner.
			raceCts.Cancel();
			foreach (Task<T> loser in pending)
			{
				_ = loser.ContinueWith(
					t =>
					{
						if (t.IsCompletedSuccessfully)
							discard(t.Result);
						else
							_ = t.Exception; // observed, so it is never reported as unobserved
					},
					CancellationToken.None,
					TaskContinuationOptions.ExecuteSynchronously,
					TaskScheduler.Default);
			}
		}

		if (failures.Count == 1)
			ExceptionDispatchInfo.Capture(failures[0]).Throw();
		throw new AggregateException("Could not connect to any address of the host.", failures);
	}
}
