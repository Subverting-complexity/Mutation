namespace CognitiveSupport;

/// <summary>
/// The <see cref="IOcrService"/> the rest of the app holds for its whole life, standing in
/// for whichever OCR service the current settings built (issue #475).
/// <para>
/// Each call asks for the current service once, at its start, and runs to the end on that
/// one, so a new key, endpoint or timeout saved during a long batch applies from the next
/// image on and never switches services under an image already being read.
/// </para>
/// </summary>
public sealed class LiveOcrService : IOcrService
{
	private readonly Func<IOcrService> _current;

	/// <param name="current">Returns the service built from the latest settings.</param>
	public LiveOcrService(Func<IOcrService> current)
	{
		_current = current ?? throw new ArgumentNullException(nameof(current));
	}

	public Task<string> ExtractText(
		OcrReadingOrder ocrReadingOrder,
		Stream imageStream,
		CancellationToken overallCancellationToken)
	{
		IOcrService service = _current();
		return service.ExtractText(ocrReadingOrder, imageStream, overallCancellationToken);
	}
}
