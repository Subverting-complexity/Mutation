using CognitiveSupport;
using Deepgram;
using OpenAI;
using OpenAI.Audio;
using System;
using System.ClientModel;
using System.Collections.Generic;

namespace Mutation.Ui.Services;

/// <summary>
/// Builds one speech-to-text service for each service definition in the settings, in the
/// order they are listed. Called at startup and again after every Settings save that adds,
/// removes or changes a service definition or a provider key (issue #475).
/// <para>
/// A service with no usable key is left out rather than built: the provider clients throw on
/// an empty key, and before this was handled that surfaced as a fatal startup error. The
/// user is warned about it instead (see <see cref="SpeechServiceApiKeys.ServicesMissingKey"/>),
/// and the service appears as soon as its key is saved.
/// </para>
/// </summary>
public static class SpeechToTextServiceFactory
{
	private const int DefaultTimeoutSeconds = 10;

	/// <exception cref="NotSupportedException">A service names a provider Mutation does not support.</exception>
	/// <exception cref="UriFormatException">A service's base domain is not a web address.</exception>
	public static IReadOnlyList<ISpeechToTextService> Create(Settings settings) =>
		Build(settings, onServiceFailed: null);

	/// <summary>
	/// Builds every service that can be built, and leaves out each one that throws instead of
	/// failing the whole list (issue #480). Used at startup only, when there is no earlier list
	/// to keep: one service with a broken saved value must not take the others down with it,
	/// or stop Mutation from starting. A save still uses <see cref="Create"/>, so a broken
	/// value there keeps the list that works and is reported.
	/// </summary>
	/// <param name="onServiceFailed">Told about each service that was left out, and why.</param>
	public static IReadOnlyList<ISpeechToTextService> CreateSkippingFailures(
		Settings settings,
		Action<SpeechToTextServiceSettings, Exception> onServiceFailed)
	{
		ArgumentNullException.ThrowIfNull(onServiceFailed);
		return Build(settings, onServiceFailed);
	}

	private static IReadOnlyList<ISpeechToTextService> Build(
		Settings settings,
		Action<SpeechToTextServiceSettings, Exception>? onServiceFailed)
	{
		ArgumentNullException.ThrowIfNull(settings);

		List<ISpeechToTextService> services = new();
		var sttSettings = settings.SpeechToTextSettings?.Services ?? Array.Empty<SpeechToTextServiceSettings>();
		foreach (var serviceSettings in sttSettings)
		{
			ISpeechToTextService? service;
			try
			{
				service = CreateOne(settings, serviceSettings);
			}
			catch (Exception ex) when (onServiceFailed is { } report)
			{
				report(serviceSettings, ex);
				continue;
			}

			if (service is not null)
				services.Add(service);
		}

		// An array, as the main window's service list has always been bound to.
		return services.ToArray();
	}

	// Null when the service has no usable key and is left out on purpose.
	private static ISpeechToTextService? CreateOne(Settings settings, SpeechToTextServiceSettings serviceSettings)
	{
		switch (serviceSettings.Provider)
		{
			case SpeechToTextProviders.OpenAi:
			{
				string apiKey = SpeechServiceApiKeys.Resolve(settings.ApiKeys?.OpenAiApiKey, serviceSettings.ApiKey);
				if (string.IsNullOrEmpty(apiKey))
					return null;
				return CreateWhisperSpeechToTextService(serviceSettings, apiKey);
			}
			case SpeechToTextProviders.Deepgram:
			{
				// ClientFactory.CreateListenRESTClient throws on an empty key.
				string apiKey = SpeechServiceApiKeys.Resolve(settings.ApiKeys?.DeepgramApiKey, serviceSettings.ApiKey);
				if (string.IsNullOrEmpty(apiKey))
					return null;
				return CreateDeepgramSpeechToTextService(serviceSettings, apiKey);
			}
			case SpeechToTextProviders.Microsoft:
			{
				// Skipped for the same reason, rather than failing every transcription with a 401.
				string apiKey = SpeechServiceApiKeys.Resolve(settings.ApiKeys?.MicrosoftApiKey, serviceSettings.ApiKey);
				if (string.IsNullOrEmpty(apiKey))
					return null;
				return CreateMicrosoftSpeechToTextService(serviceSettings, apiKey);
			}
			default:
				throw new NotSupportedException($"The SpeechToText service '{serviceSettings.Provider}' is not supported.");
		}
	}

	private static ISpeechToTextService CreateWhisperSpeechToTextService(SpeechToTextServiceSettings serviceSettings, string apiKey)
	{
		string baseDomain = serviceSettings.BaseDomain?.Trim() ?? string.Empty;
		string modelId = serviceSettings.ModelId ?? string.Empty;

		AudioClient audioClient;
		if (!string.IsNullOrEmpty(baseDomain))
		{
			if (!baseDomain.EndsWith("/v1") && !baseDomain.EndsWith("/v1/"))
			{
				baseDomain = baseDomain.TrimEnd('/') + "/v1/";
			}
			var options = OpenAiClientOptionsFactory.Create(new Uri(baseDomain));
			var client = new OpenAIClient(new ApiKeyCredential(apiKey), options);
			audioClient = client.GetAudioClient(modelId);
		}
		else
		{
			audioClient = new AudioClient(modelId, new ApiKeyCredential(apiKey), OpenAiClientOptionsFactory.Create());
		}

		return new OpenAiSpeechToTextService(
			serviceSettings.Name ?? string.Empty,
			audioClient,
			TimeoutOrDefault(serviceSettings));
	}

	private static ISpeechToTextService CreateDeepgramSpeechToTextService(SpeechToTextServiceSettings serviceSettings, string apiKey)
	{
		Deepgram.Clients.Interfaces.v1.IListenRESTClient deepgramClient = ClientFactory.CreateListenRESTClient(apiKey);

		return new DeepgramSpeechToTextService(
			serviceSettings.Name ?? string.Empty,
			deepgramClient,
			serviceSettings.ModelId ?? string.Empty,
			TimeoutOrDefault(serviceSettings));
	}

	private static ISpeechToTextService CreateMicrosoftSpeechToTextService(SpeechToTextServiceSettings serviceSettings, string apiKey)
	{
		// The shared client's own timeout is off: the service gives each attempt its own
		// deadline, growing with every retry.
		var httpClient = SharedHttp.CreateClient();

		return new MicrosoftSpeechToTextService(
			serviceSettings.Name ?? string.Empty,
			httpClient,
			serviceSettings.BaseDomain,
			apiKey,
			serviceSettings.ModelId,
			TimeoutOrDefault(serviceSettings));
	}

	private static int TimeoutOrDefault(SpeechToTextServiceSettings serviceSettings) =>
		serviceSettings.TimeoutSeconds > 0 ? serviceSettings.TimeoutSeconds : DefaultTimeoutSeconds;
}
