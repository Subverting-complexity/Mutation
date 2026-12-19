using System.Text.Json;

namespace CognitiveSupport;

/// <summary>
/// Text that changes whenever the settings a provider service is built from change, so
/// <see cref="RebuildingServiceHolder{T}"/> rebuilds on exactly those saves (issue #475).
/// <para>
/// Each fingerprint holds only what the service's constructor reads. Anything the app reads
/// from <see cref="Settings"/> at the moment of use is left out on purpose — prompts above
/// all. A speech service's prompt is passed in with each request, so including it would
/// rebuild every speech service whenever someone types in the main window's prompt box.
/// </para>
/// <para>
/// The values are written as JSON rather than joined with a separator, so a key or a name
/// that happens to contain the separator cannot make two different settings look the same.
/// The LLM model list is written whole, so a field added to <see cref="LlmModelConfig"/>
/// later is covered without anyone remembering to add it here.
/// The speech-to-text part is the exception: it names each field so it can leave the prompt
/// out, so a field added to <see cref="SpeechToTextServiceSettings"/> must be added there too.
/// </para>
/// </summary>
public static class ServiceSettingsFingerprint
{
	/// <summary>The AI services: both provider keys, the timeout, the retry count and every model.</summary>
	public static string Llm(Settings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		var llm = settings.LlmSettings;
		return JsonSerializer.Serialize(new
		{
			OpenAiKey = settings.ApiKeys?.OpenAiApiKey,
			AnthropicKey = settings.ApiKeys?.AnthropicApiKey,
			TimeoutSeconds = llm?.TimeoutSeconds,
			RetryCount = llm?.RetryCount,
			Models = llm?.Models,
		});
	}

	/// <summary>The OCR service: its key, its endpoint and its timeout.</summary>
	public static string Ocr(Settings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		var vision = settings.AzureComputerVisionSettings;
		return JsonSerializer.Serialize(new
		{
			ApiKey = vision?.ApiKey,
			Endpoint = vision?.Endpoint,
			TimeoutSeconds = vision?.TimeoutSeconds,
		});
	}

	/// <summary>
	/// The speech-to-text services: the three central provider keys and, for each service in
	/// order, everything but its prompt.
	/// </summary>
	public static string SpeechToText(Settings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		var services = settings.SpeechToTextSettings?.Services ?? Array.Empty<SpeechToTextServiceSettings>();
		return JsonSerializer.Serialize(new
		{
			OpenAiKey = settings.ApiKeys?.OpenAiApiKey,
			DeepgramKey = settings.ApiKeys?.DeepgramApiKey,
			MicrosoftKey = settings.ApiKeys?.MicrosoftApiKey,
			Services = services.Select(service => new
			{
				Name = service?.Name,
				Provider = service?.Provider,
				ApiKey = service?.ApiKey,
				BaseDomain = service?.BaseDomain,
				ModelId = service?.ModelId,
				TimeoutSeconds = service?.TimeoutSeconds,
			}).ToArray(),
		});
	}
}
