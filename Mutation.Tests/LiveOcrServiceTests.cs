using CognitiveSupport;

namespace Mutation.Tests;

// Issue #475: a new OCR key, endpoint or timeout saved during a batch applies from the next
// image on, and never switches services under an image already being read.
public class LiveOcrServiceTests
{
	[Fact]
	public async Task ACallInFlight_FinishesOnItsOwnService_AndTheNextCallUsesTheNewOne()
	{
		var oldService = new GatedOcrService();
		var newService = new GatedOcrService();
		newService.Release("from new");
		IOcrService current = oldService;
		var live = new LiveOcrService(() => current);
		using var image = new MemoryStream(new byte[] { 1, 2, 3 });

		Task<string> running = live.ExtractText(OcrReadingOrder.TopToBottomColumnAware, image, CancellationToken.None);
		current = newService; // A save rebuilds the service while the first image is being read.
		oldService.Release("from old");

		Assert.Equal("from old", await running);
		Assert.Equal("from new", await live.ExtractText(OcrReadingOrder.TopToBottomColumnAware, image, CancellationToken.None));
		Assert.Equal(1, oldService.CallCount);
		Assert.Equal(1, newService.CallCount);
	}

	[Fact]
	public async Task ACall_PassesEveryArgumentThrough()
	{
		var service = new GatedOcrService();
		service.Release("ok");
		var live = new LiveOcrService(() => service);
		using var image = new MemoryStream(new byte[] { 1 });
		using var cts = new CancellationTokenSource();

		await live.ExtractText(OcrReadingOrder.LeftToRightTopToBottom, image, cts.Token);

		Assert.Equal(OcrReadingOrder.LeftToRightTopToBottom, service.LastOrder);
		Assert.Same(image, service.LastStream);
		Assert.Equal(cts.Token, service.LastCancellationToken);
	}

	[Fact]
	public void Constructor_NullSource_Throws()
	{
		Assert.Throws<ArgumentNullException>(() => new LiveOcrService(null!));
	}

	private sealed class GatedOcrService : IOcrService
	{
		private readonly TaskCompletionSource<string> _text = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public int CallCount { get; private set; }
		public OcrReadingOrder LastOrder { get; private set; }
		public Stream? LastStream { get; private set; }
		public CancellationToken LastCancellationToken { get; private set; }

		public void Release(string text) => _text.SetResult(text);

		public Task<string> ExtractText(OcrReadingOrder ocrReadingOrder, Stream imageStream, CancellationToken overallCancellationToken)
		{
			CallCount++;
			LastOrder = ocrReadingOrder;
			LastStream = imageStream;
			LastCancellationToken = overallCancellationToken;
			return _text.Task;
		}
	}
}
