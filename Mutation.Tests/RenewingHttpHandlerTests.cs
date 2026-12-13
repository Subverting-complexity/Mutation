using System.Net;
using System.Net.Http;
using CognitiveSupport;

namespace Mutation.Tests;

/// <summary>
/// Issue #471: after a network change the app must stop reusing connections opened on the
/// old network, without cutting off a request that is still running on one.
/// </summary>
public class RenewingHttpHandlerTests
{
	private sealed class CountingHandler : HttpMessageHandler
	{
		public int Requests;
		public bool Disposed;
		public readonly TaskCompletionSource DisposedSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref Requests);
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
		}

		protected override void Dispose(bool disposing)
		{
			Disposed = true;
			DisposedSignal.TrySetResult();
			base.Dispose(disposing);
		}
	}

	private static (RenewingHttpHandler Handler, List<CountingHandler> Inners) Create(TimeSpan retireAfter)
	{
		var inners = new List<CountingHandler>();
		var handler = new RenewingHttpHandler(() => { var h = new CountingHandler(); inners.Add(h); return h; }, retireAfter, TimeProvider.System);
		return (handler, inners);
	}

	[Fact]
	public async Task AfterRenew_LaterRequestsGoThroughANewInnerHandler()
	{
		var (handler, inners) = Create(Timeout.InfiniteTimeSpan);
		using var client = new HttpClient(handler);

		await client.GetAsync("http://example.invalid/");
		handler.Renew();
		await client.GetAsync("http://example.invalid/");

		Assert.Equal(2, inners.Count);
		Assert.Equal(1, inners[0].Requests);
		Assert.Equal(1, inners[1].Requests);
	}

	[Fact]
	public void Renew_DoesNotDisposeTheOldHandlerAtOnce()
	{
		var (handler, inners) = Create(Timeout.InfiniteTimeSpan);

		handler.Renew();

		Assert.False(inners[0].Disposed);
	}

	[Fact]
	public async Task ARequestRunningDuringRenew_CompletesOnTheOldHandler()
	{
		var release = new TaskCompletionSource<HttpResponseMessage>();
		var slow = new HeldHandler(release.Task);
		var created = 0;
		using var handler = new RenewingHttpHandler(
			() => created++ == 0 ? slow : new CountingHandler(), Timeout.InfiniteTimeSpan, TimeProvider.System);
		using var client = new HttpClient(handler);

		Task<HttpResponseMessage> running = client.GetAsync("http://example.invalid/");
		await slow.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
		handler.Renew();
		release.SetResult(new HttpResponseMessage(HttpStatusCode.Accepted));

		HttpResponseMessage response = await running.WaitAsync(TimeSpan.FromSeconds(10));
		Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
		Assert.False(slow.Disposed);
	}

	private sealed class HeldHandler(Task<HttpResponseMessage> reply) : HttpMessageHandler
	{
		public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
		public bool Disposed;

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Started.TrySetResult();
			return reply;
		}

		protected override void Dispose(bool disposing)
		{
			Disposed = true;
			base.Dispose(disposing);
		}
	}

	[Fact]
	public async Task Renew_DisposesTheOldHandlerOnceTheRetireDelayHasPassed()
	{
		// Short but not zero, so the asynchronous retire path runs rather than an immediate one.
		var (handler, inners) = Create(TimeSpan.FromMilliseconds(20));

		handler.Renew();

		await inners[0].DisposedSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
		Assert.False(inners[1].Disposed);
	}

	[Fact]
	public void Dispose_DisposesTheCurrentHandler_AndLaterRenewsDoNothing()
	{
		var (handler, inners) = Create(Timeout.InfiniteTimeSpan);

		handler.Dispose();
		handler.Renew();

		Assert.True(inners[0].Disposed);
		Assert.Single(inners);
	}

	[Fact]
	public void SharedSocketsHandler_RacesAddresses_AndLimitsConnectionReuse()
	{
		using SocketsHttpHandler inner = SharedHttp.CreateSocketsHandler();

		Assert.NotNull(inner.ConnectCallback);
		Assert.Equal(TimeSpan.FromMinutes(2), inner.PooledConnectionLifetime);
		Assert.False(inner.UseCookies);
		Assert.False(inner.AllowAutoRedirect);
	}

	[Fact]
	public void SharedClient_HasNoTimeoutOfItsOwn()
	{
		using HttpClient client = SharedHttp.CreateClient();

		Assert.Equal(Timeout.InfiniteTimeSpan, client.Timeout);
	}
}
