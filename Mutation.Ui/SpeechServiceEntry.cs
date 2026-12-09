using System;
using System.Collections.Generic;
using CognitiveSupport;
using Mutation.Ui.Views.SettingsUi;

namespace Mutation.Ui;

// INotifyPropertyChanged row wrapper around a single SpeechToTextServiceSettings,
// bound by the Speech settings page's per-service expander list. Field setters
// mutate the wrapped model in place, so the array the page hands back to settings
// stays current without rebuilding on every keystroke (only add/delete rebuild it).
public sealed class SpeechServiceEntry : System.ComponentModel.INotifyPropertyChanged
{
	private static readonly IReadOnlyList<SpeechToTextProviders> _providerOptions =
		new[] { SpeechToTextProviders.None, SpeechToTextProviders.OpenAi, SpeechToTextProviders.Deepgram, SpeechToTextProviders.Microsoft };

	private readonly SpeechToTextServiceSettings _model;

	public SpeechServiceEntry(SpeechToTextServiceSettings model)
	{
		_model = model ?? throw new ArgumentNullException(nameof(model));
	}

	internal SpeechToTextServiceSettings Model => _model;

	public IReadOnlyList<SpeechToTextProviders> ProviderOptions => _providerOptions;

	public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

	// Shown in the expander header; falls back to a placeholder when unnamed so the
	// header never collapses to an empty, unfocusable strip for screen-reader users.
	public string HeaderText =>
		string.IsNullOrWhiteSpace(_model.Name) ? "(unnamed service)" : _model.Name!;

	public string Name
	{
		get => _model.Name ?? string.Empty;
		set
		{
			string v = value ?? string.Empty;
			if (string.Equals(_model.Name, v, StringComparison.Ordinal)) return;
			_model.Name = v;
			OnPropertyChanged(nameof(Name));
			OnPropertyChanged(nameof(HeaderText));
		}
	}

	public SpeechToTextProviders Provider
	{
		get => _model.Provider;
		set
		{
			if (_model.Provider == value) return;
			_model.Provider = value;
			OnPropertyChanged(nameof(Provider));

			// A new service also starts with OpenAI's prompt, a sentence. Deepgram and Microsoft
			// read a prompt with no keyterms: line as a list of terms, so that sentence would be
			// sent as junk terms. Clear it while it is still the untouched default.
			if (KeytermPromptNormalizer.TakesKeyterms(value)
				&& string.Equals(_model.SpeechToTextPrompt?.Trim(), SettingsDefaults.Speech.DefaultServicePrompt, StringComparison.Ordinal))
				SpeechToTextPrompt = string.Empty;

			// A new service starts with OpenAI's address and model. Left in place after a
			// switch to Microsoft, the address would send the Azure key to OpenAI's server
			// and the model would name whisper-1, so clear whichever still holds the
			// untouched OpenAI default. A value the user typed is kept.
			if (value == SpeechToTextProviders.Microsoft)
			{
				if (IsOpenAiDefaultBaseDomain(_model.BaseDomain))
					BaseDomain = string.Empty;
				if (string.Equals(_model.ModelId?.Trim(), SettingsDefaults.Speech.DefaultServiceModelId, StringComparison.OrdinalIgnoreCase))
					ModelId = string.Empty;
			}
			// And the way back: a service switched to Microsoft and then back to OpenAI would
			// otherwise keep the blanks, and OpenAI needs a model. Only blanks are filled.
			else if (value == SpeechToTextProviders.OpenAi)
			{
				if (string.IsNullOrWhiteSpace(_model.BaseDomain))
					BaseDomain = SettingsDefaults.Speech.DefaultServiceBaseDomain;
				if (string.IsNullOrWhiteSpace(_model.ModelId))
					ModelId = SettingsDefaults.Speech.DefaultServiceModelId;
			}
		}
	}

	public string ApiKey
	{
		get => _model.ApiKey ?? string.Empty;
		set
		{
			string v = value ?? string.Empty;
			if (string.Equals(_model.ApiKey, v, StringComparison.Ordinal)) return;
			_model.ApiKey = v;
			OnPropertyChanged(nameof(ApiKey));
		}
	}

	public string BaseDomain
	{
		get => _model.BaseDomain ?? string.Empty;
		set
		{
			string v = value ?? string.Empty;
			if (string.Equals(_model.BaseDomain, v, StringComparison.Ordinal)) return;
			_model.BaseDomain = v;
			OnPropertyChanged(nameof(BaseDomain));
		}
	}

	public string ModelId
	{
		get => _model.ModelId ?? string.Empty;
		set
		{
			string v = value ?? string.Empty;
			if (string.Equals(_model.ModelId, v, StringComparison.Ordinal)) return;
			_model.ModelId = v;
			OnPropertyChanged(nameof(ModelId));
		}
	}

	public string SpeechToTextPrompt
	{
		get => _model.SpeechToTextPrompt ?? string.Empty;
		set
		{
			string v = value ?? string.Empty;
			if (string.Equals(_model.SpeechToTextPrompt, v, StringComparison.Ordinal)) return;
			_model.SpeechToTextPrompt = v;
			OnPropertyChanged(nameof(SpeechToTextPrompt));
		}
	}

	// NumberBox.Value is a double; the model stores an int.
	public double TimeoutSeconds
	{
		get => _model.TimeoutSeconds;
		set
		{
			if (double.IsNaN(value)) return;
			int v = (int)value;
			if (_model.TimeoutSeconds == v) return;
			_model.TimeoutSeconds = v;
			OnPropertyChanged(nameof(TimeoutSeconds));
		}
	}

	// The OpenAI default address, with or without its trailing slash.
	private static bool IsOpenAiDefaultBaseDomain(string? baseDomain) =>
		string.Equals(
			baseDomain?.Trim().TrimEnd('/'),
			SettingsDefaults.Speech.DefaultServiceBaseDomain.TrimEnd('/'),
			StringComparison.OrdinalIgnoreCase);

	private void OnPropertyChanged(string propertyName) =>
		PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
}
