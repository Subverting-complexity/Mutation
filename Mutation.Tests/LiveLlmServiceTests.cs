using CognitiveSupport;

namespace Mutation.Tests;

// Issue #475: the AI service can be rebuilt by a settings save at any moment. A request
// already running must finish on the service it started with, and the next request must
// reach the new one.
public class LiveLlmServiceTests
{
	private static readonly IList<LlmChatMessage> Messages = new List<LlmChatMessage>
	{
		new(LlmChatRole.User, "hi"),
	};

	[Fact]
	public async Task ACallInFlight_FinishesOnItsOwnService_AndTheNextCallUsesTheNewOne()
	{
		var oldService = new GatedLlmService();
		var newService = new GatedLlmService();
		newService.Release("from new");
		ILlmService current = oldService;
		var live = new LiveLlmService(() => current);

		Task<string> running = live.CreateChatCompletion(Messages, "gpt-4.1");
		current = newService; // A save rebuilds the service while the first call waits.
		oldService.Release("from old");

		Assert.Equal("from old", await running);
		Assert.Equal("from new", await live.CreateChatCompletion(Messages, "gpt-4.1"));
		Assert.Equal(1, oldService.CallCount);
		Assert.Equal(1, newService.CallCount);
	}

	[Fact]
	public async Task EachCall_ReadsTheCurrentServiceExactlyOnce()
	{
		var service = new GatedLlmService();
		service.Release("ok");
		int reads = 0;
		var live = new LiveLlmService(() => { reads++; return service; });

		await live.CreateChatCompletion(Messages, "gpt-4.1");
		await live.CreateChatCompletion(Messages, "gpt-4.1");

		Assert.Equal(2, reads);
	}

	[Fact]
	public async Task ACall_PassesEveryArgumentThrough()
	{
		var service = new GatedLlmService();
		service.Release("ok");
		var live = new LiveLlmService(() => service);
		var options = new LlmRequestOptions { FastMode = true };
		using var cts = new CancellationTokenSource();

		await live.CreateChatCompletion(Messages, "claude-sonnet-4-6", options, cts.Token);

		Assert.Same(Messages, service.LastMessages);
		Assert.Equal("claude-sonnet-4-6", service.LastModel);
		Assert.Same(options, service.LastOptions);
		Assert.Equal(cts.Token, service.LastCancellationToken);
	}

	[Fact]
	public void Constructor_NullSource_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new LiveLlmService(null!));
	}

	private sealed class GatedLlmService : ILlmService
	{
		private readonly TaskCompletionSource<string> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public int CallCount { get; private set; }
		public IList<LlmChatMessage>? LastMessages { get; private set; }
		public string? LastModel { get; private set; }
		public LlmRequestOptions? LastOptions { get; private set; }
		public CancellationToken LastCancellationToken { get; private set; }

		public void Release(string answer) => _answer.SetResult(answer);

		public Task<string> CreateChatCompletion(
			IList<LlmChatMessage> messages,
			string llmModelName,
			LlmRequestOptions? options = null,
			CancellationToken cancellationToken = default)
		{
			CallCount++;
			LastMessages = messages;
			LastModel = llmModelName;
			LastOptions = options;
			LastCancellationToken = cancellationToken;
			return _answer.Task;
		}
	}
}
