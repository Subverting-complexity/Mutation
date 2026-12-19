namespace CognitiveSupport;

public class CompositeLlmService : ILlmService
{
	private readonly ILlmService? _openAiService;
	private readonly ILlmService? _anthropicService;
	private readonly IReadOnlyDictionary<string, LlmProvider> _modelProviders;

	public CompositeLlmService(
		ILlmService? openAiService,
		ILlmService? anthropicService,
		IReadOnlyDictionary<string, LlmProvider> modelProviders)
	{
		_openAiService = openAiService;
		_anthropicService = anthropicService;
		_modelProviders = modelProviders ?? throw new ArgumentNullException(nameof(modelProviders));
	}

	public Task<string> CreateChatCompletion(
		IList<LlmChatMessage> messages,
		string llmModelName,
		LlmRequestOptions? options = null,
		CancellationToken cancellationToken = default)
	{
		if (!_modelProviders.TryGetValue(llmModelName, out var provider))
			throw new InvalidOperationException(
				$"Model '{llmModelName}' is not configured in LlmSettings.Models. " +
				"Add it, with its provider, under AI assistance in Settings, then press Save.");

		switch (provider)
		{
			case LlmProvider.Anthropic:
				if (_anthropicService == null)
					throw new InvalidOperationException(
						$"Model '{llmModelName}' is an Anthropic model but no Anthropic API key is configured. " +
						"Add the Anthropic API key (AnthropicApiKey) under API keys in Settings, then press Save.");
				return _anthropicService.CreateChatCompletion(messages, llmModelName, options, cancellationToken);

			case LlmProvider.OpenAI:
				if (_openAiService == null)
					throw new InvalidOperationException(
						$"Model '{llmModelName}' is an OpenAI model but no OpenAI API key is configured. " +
						"Add the OpenAI API key (OpenAiApiKey) under API keys in Settings, then press Save.");
				return _openAiService.CreateChatCompletion(messages, llmModelName, options, cancellationToken);

			default:
				throw new InvalidOperationException(
					$"Unsupported LlmProvider '{provider}' for model '{llmModelName}'.");
		}
	}
}
