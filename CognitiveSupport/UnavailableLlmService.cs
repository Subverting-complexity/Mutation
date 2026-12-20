namespace CognitiveSupport;

/// <summary>
/// Stands in for the AI service when it could not be built from the saved settings at
/// startup (issue #480). Mutation starts anyway, and every request fails with a message that
/// says why and how to fix it, rather than the whole app refusing to open. A save that
/// fixes the settings replaces this with the real service.
/// </summary>
public sealed class UnavailableLlmService : ILlmService
{
	/// <param name="message">What the user is told on each request: what failed and how to fix it.</param>
	public UnavailableLlmService(string message)
	{
		Message = string.IsNullOrWhiteSpace(message)
			? throw new ArgumentException("A message is required.", nameof(message))
			: message;
	}

	/// <summary>The text of the exception each request throws.</summary>
	public string Message { get; }

	public Task<string> CreateChatCompletion(
		IList<LlmChatMessage> messages,
		string llmModelName,
		LlmRequestOptions? options = null,
		CancellationToken cancellationToken = default) =>
		Task.FromException<string>(new InvalidOperationException(Message));
}
