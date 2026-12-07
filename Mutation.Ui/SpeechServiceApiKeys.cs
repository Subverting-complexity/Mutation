using System;
using System.Collections.Generic;
using CognitiveSupport;
using Mutation.Ui.Views.SettingsUi;

namespace Mutation.Ui;

// Which API key each configured speech-to-text service uses, and which services have
// none. A service with no usable key is skipped at startup rather than crashing it, and
// its name goes into the warning that opens the API keys tab.
internal static class SpeechServiceApiKeys
{
	// Names of configured speech-to-text services that have no resolvable API key.
	internal static List<string> ServicesMissingKey(Settings settings)
	{
		var missing = new List<string>();
		var sttSettings = settings.SpeechToTextSettings?.Services ?? Array.Empty<SpeechToTextServiceSettings>();
		foreach (var serviceSettings in sttSettings)
		{
			// Only providers that require a key participate; unknown/None providers are ignored.
			if (!TryGetCentralKey(settings, serviceSettings.Provider, out string? rootKey))
				continue;

			string apiKey = Resolve(rootKey, serviceSettings.ApiKey);
			if (string.IsNullOrEmpty(apiKey))
			{
				string name = string.IsNullOrWhiteSpace(serviceSettings.Name)
					? serviceSettings.Provider.ToString()
					: serviceSettings.Name!;
				missing.Add(name);
			}
		}

		return missing;
	}

	// The central key for a provider that needs one; false for a provider that needs none.
	private static bool TryGetCentralKey(Settings settings, SpeechToTextProviders provider, out string? rootKey)
	{
		rootKey = provider switch
		{
			SpeechToTextProviders.OpenAi => settings.ApiKeys?.OpenAiApiKey,
			SpeechToTextProviders.Deepgram => settings.ApiKeys?.DeepgramApiKey,
			SpeechToTextProviders.Microsoft => settings.ApiKeys?.MicrosoftApiKey,
			_ => null,
		};

		return provider is SpeechToTextProviders.OpenAi
			or SpeechToTextProviders.Deepgram
			or SpeechToTextProviders.Microsoft;
	}

	// Resolve the API key for a speech service: the per-service key is an optional
	// override that wins when set; otherwise the central root-level key is used.
	// A placeholder value counts as "not set" so it never shadows a real root key.
	internal static string Resolve(string? rootKey, string? overrideKey)
	{
		string ov = overrideKey?.Trim() ?? string.Empty;
		if (ov.Length > 0 && ov != SettingsDefaults.PlaceholderValue)
			return ov;

		string root = rootKey?.Trim() ?? string.Empty;
		return root == SettingsDefaults.PlaceholderValue ? string.Empty : root;
	}
}
