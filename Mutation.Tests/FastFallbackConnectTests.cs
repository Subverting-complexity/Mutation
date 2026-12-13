using System.Net;
using System.Net.Sockets;
using CognitiveSupport;

namespace Mutation.Tests;

/// <summary>
/// Issue #471: after a fibre reconnect a stale IPv6 route made every connect hang, and .NET
/// only tried IPv4 once IPv6 gave up, long after the dictation timeout. These pin the race
/// that replaced it. The "connections" are strings, so no test touches the network, and no
/// test depends on a tight timing window: a hung attempt waits on its token, and a head
/// start that must not be waited for is an hour long.
/// </summary>
public class FastFallbackConnectTests
{
	private static readonly IPAddress V6A = IPAddress.Parse("2001:db8::1");
	private static readonly IPAddress V6B = IPAddress.Parse("2001:db8::2");
	private static readonly IPAddress V4A = IPAddress.Parse("192.0.2.1");
	private static readonly IPAddress V4B = IPAddress.Parse("192.0.2.2");
	private static readonly TimeSpan OneHour = TimeSpan.FromHours(1);
	private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(10);

	private static Task<string> Hang(CancellationToken token) =>
		Task.Delay(Timeout.InfiniteTimeSpan, token).ContinueWith<string>(
			_ => throw new OperationCanceledException(token), TaskScheduler.Default);

	private static Task<string> Race(
		IReadOnlyList<IPAddress> addresses,
		Func<IPAddress, CancellationToken, Task<string>> attempt,
		TimeSpan delay,
		Action<string>? discard = null,
		CancellationToken cancellationToken = default) =>
		FastFallbackConnect.RaceAsync(addresses, attempt, discard ?? (_ => { }), delay, TimeProvider.System, cancellationToken);

	[Fact]
	public void Interleave_AlternatesFamilies_StartingWithTheFirstAddress()
	{
		Assert.Equal(new[] { V6A, V4A, V6B, V4B }, FastFallbackConnect.InterleaveByFamily(new[] { V6A, V6B, V4A, V4B }));
		Assert.Equal(new[] { V4A, V6A, V4B, V6B }, FastFallbackConnect.InterleaveByFamily(new[] { V4A, V4B, V6A, V6B }));
	}

	[Fact]
	public void Interleave_KeepsASingleFamilyInOrder()
	{
		Assert.Equal(new[] { V4A, V4B }, FastFallbackConnect.InterleaveByFamily(new[] { V4A, V4B }));
		Assert.Empty(FastFallbackConnect.InterleaveByFamily(Array.Empty<IPAddress>()));
	}

	[Fact]
	public async Task FirstAddressConnects_IsUsed_AndTheNextIsNeverStarted()
	{
		var started = new List<IPAddress>();
		string result = await Race(new[] { V6A, V4A }, (a, _) => { started.Add(a); return Task.FromResult(a.ToString()); }, OneHour);

		Assert.Equal(V6A.ToString(), result);
		Assert.Equal(new[] { V6A }, started);
	}

	[Fact]
	public async Task DeadIPv6ThatHangs_IPv4WinsAfterTheHeadStart_AndIPv6IsCancelled()
	{
		CancellationToken ipv6Token = default;
		string result = await Race(
			new[] { V6A, V4A },
			(a, token) =>
			{
				if (a.Equals(V6A))
				{
					ipv6Token = token;
					return Hang(token);
				}
				return Task.FromResult("ipv4");
			},
			Short);

		Assert.Equal("ipv4", result);
		Assert.True(ipv6Token.IsCancellationRequested);
	}

	[Fact]
	public async Task AnAttemptThatFails_StartsTheNextAtOnce_WithoutWaitingForTheHeadStart()
	{
		// An hour-long head start would time the test out if the failure did not cut it short.
		string result = await Race(
			new[] { V6A, V4A },
			(a, _) => a.Equals(V6A)
				? Task.FromException<string>(new SocketException((int)SocketError.NetworkUnreachable))
				: Task.FromResult("ipv4"),
			OneHour).WaitAsync(TimeSpan.FromSeconds(10));

		Assert.Equal("ipv4", result);
	}

	[Fact]
	public async Task AnAttemptThatThrowsBeforeReturningATask_CountsAsAFailure()
	{
		string result = await Race(
			new[] { V6A, V4A },
			(a, _) => a.Equals(V6A) ? throw new SocketException((int)SocketError.AddressFamilyNotSupported) : Task.FromResult("ipv4"),
			OneHour).WaitAsync(TimeSpan.FromSeconds(10));

		Assert.Equal("ipv4", result);
	}

	[Fact]
	public async Task OneAddressThatFails_RethrowsItsOwnException()
	{
		var failure = new SocketException((int)SocketError.ConnectionRefused);
		var thrown = await Assert.ThrowsAsync<SocketException>(() => Race(new[] { V4A }, (_, _) => Task.FromException<string>(failure), OneHour));

		Assert.Same(failure, thrown);
	}

	[Fact]
	public async Task EveryAddressFails_ThrowsAllTheFailuresTogether()
	{
		var thrown = await Assert.ThrowsAsync<AggregateException>(() => Race(
			new[] { V6A, V4A },
			(_, _) => Task.FromException<string>(new SocketException((int)SocketError.HostUnreachable)),
			OneHour));

		Assert.Equal(2, thrown.InnerExceptions.Count);
		Assert.All(thrown.InnerExceptions, e => Assert.IsType<SocketException>(e));
	}

	[Fact]
	public async Task NoAddresses_ThrowsHostNotFound()
	{
		var thrown = await Assert.ThrowsAsync<SocketException>(() => Race(Array.Empty<IPAddress>(), (_, _) => Task.FromResult("x"), OneHour));

		Assert.Equal(SocketError.HostNotFound, thrown.SocketErrorCode);
	}

	[Fact]
	public async Task EveryAttemptHangs_TheCallersCancellationEndsTheRace()
	{
		using var cts = new CancellationTokenSource();
		Task<string> race = Race(new[] { V6A, V4A }, (_, token) => Hang(token), Short, cancellationToken: cts.Token);

		await Task.Delay(50);
		cts.Cancel();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => race.WaitAsync(TimeSpan.FromSeconds(10)));
	}

	[Fact]
	public async Task ALoserThatConnectsAfterTheWinner_IsDiscarded()
	{
		var lateIPv6 = new TaskCompletionSource<string>();
		var discarded = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

		string result = await Race(
			new[] { V6A, V4A },
			(a, _) => a.Equals(V6A) ? lateIPv6.Task : Task.FromResult("ipv4"),
			Short,
			discard: loser => discarded.TrySetResult(loser));

		Assert.Equal("ipv4", result);

		lateIPv6.SetResult("ipv6");
		Assert.Equal("ipv6", await discarded.Task.WaitAsync(TimeSpan.FromSeconds(10)));
	}
}
