namespace CognitiveSupport;

/// <summary>
/// Stands in for the OCR service when it could not be built from the saved settings at
/// startup (issue #480). Mutation starts anyway, and every OCR request fails with a message
/// that says why and how to fix it, rather than the whole app refusing to open. A save that
/// fixes the settings replaces this with the real service.
/// </summary>
public sealed class UnavailableOcrService : IOcrService
{
	/// <param name="message">What the user is told on each request: what failed and how to fix it.</param>
	public UnavailableOcrService(string message)
	{
		Message = string.IsNullOrWhiteSpace(message)
			? throw new ArgumentException("A message is required.", nameof(message))
			: message;
	}

	/// <summary>The text of the exception each request throws.</summary>
	public string Message { get; }

	public Task<string> ExtractText(
		OcrReadingOrder ocrReadingOrder,
		Stream imageStream,
		CancellationToken overallCancellationToken) =>
		Task.FromException<string>(new InvalidOperationException(Message));
}
