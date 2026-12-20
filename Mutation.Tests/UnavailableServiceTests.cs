using CognitiveSupport;

namespace Mutation.Tests;

// Issue #480: the stand-ins used when the AI or OCR service could not start fail each request
// with the message that says what to fix, rather than doing nothing.
public class UnavailableServiceTests
{
	[Fact]
	public async Task UnavailableLlmService_FailsEachRequest_WithItsMessage()
	{
		var service = new UnavailableLlmService("The AI services could not be started.");

		var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
			service.CreateChatCompletion(new List<LlmChatMessage> { new(LlmChatRole.User, "hi") }, "gpt-4.1"));

		Assert.Equal("The AI services could not be started.", ex.Message);
	}

	[Fact]
	public async Task UnavailableOcrService_FailsEachRequest_WithItsMessage()
	{
		var service = new UnavailableOcrService("The OCR service could not be started.");
		using var image = new MemoryStream(new byte[] { 1 });

		var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
			service.ExtractText(OcrReadingOrder.TopToBottomColumnAware, image, CancellationToken.None));

		Assert.Equal("The OCR service could not be started.", ex.Message);
	}

	[Fact]
	public void ABlankMessage_IsRefused()
	{
		Assert.Throws<ArgumentException>(() => new UnavailableLlmService(" "));
		Assert.Throws<ArgumentException>(() => new UnavailableOcrService(""));
	}
}
