namespace CognitiveSupport;

/// <summary>
/// The <see cref="ILlmService"/> the rest of the app holds for its whole life, standing in
/// for whichever AI service the current settings built (issue #475).
/// <para>
/// Each call asks for the current service once, at its start, and runs to the end on that
/// one. A settings save that builds a new service part way through a call therefore does
/// not touch it; the next call gets the new service.
/// </para>
/// </summary>
public sealed class LiveLlmService : ILlmService
{
	private readonly Func<ILlmService> _current;

	/// <param name="current">Returns the service built from the latest settings.</param>
	public LiveLlmService(Func<ILlmService> current)
	{
		_current = current ?? throw new ArgumentNullException(nameof(current));
	}

	public Task<string> CreateChatCompletion(
		IList<LlmChatMessage> messages,
		string llmModelName,
		LlmRequestOptions? options = null,
		CancellationToken cancellationToken = default)
	{
		ILlmService service = _current();
		return service.CreateChatCompletion(messages, llmModelName, options, cancellationToken);
	}
}
