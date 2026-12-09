using CognitiveSupport;
using Mutation.Ui;
using Mutation.Ui.Views.SettingsUi;

namespace Mutation.Tests;

/// <summary>
/// Issue #460: how a Microsoft speech service is set up. A new service definition starts
/// with OpenAI's address and model, and a Microsoft service with no usable key must be
/// skipped at startup and named in the missing-key warning, as OpenAI and Deepgram are.
/// </summary>
public class MicrosoftServiceSettingsTests
{
	private const string AzureKey = "0123456789abcdef0123456789abcdef";

	// --- Switching a new service to Microsoft ---

	[Fact]
	public void SwitchingANewServiceToMicrosoftClearsTheOpenAiAddressAndModel()
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings
		{
			Provider = SpeechToTextProviders.OpenAi,
			BaseDomain = SettingsDefaults.Speech.DefaultServiceBaseDomain,
			ModelId = SettingsDefaults.Speech.DefaultServiceModelId,
		});
		var changed = new List<string?>();
		entry.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		entry.Provider = SpeechToTextProviders.Microsoft;

		Assert.Equal(string.Empty, entry.BaseDomain);
		Assert.Equal(string.Empty, entry.ModelId);
		// The boxes on screen are bound to these, so they must hear about the change.
		Assert.Contains(nameof(SpeechServiceEntry.BaseDomain), changed);
		Assert.Contains(nameof(SpeechServiceEntry.ModelId), changed);
	}

	[Fact]
	public void SwitchingToMicrosoftAndBackToOpenAiRestoresTheOpenAiAddressAndModel()
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings
		{
			Provider = SpeechToTextProviders.OpenAi,
			BaseDomain = SettingsDefaults.Speech.DefaultServiceBaseDomain,
			ModelId = SettingsDefaults.Speech.DefaultServiceModelId,
		});

		entry.Provider = SpeechToTextProviders.Microsoft;
		var changed = new List<string?>();
		entry.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
		entry.Provider = SpeechToTextProviders.OpenAi;

		// OpenAI needs a model; a blank one would fail every transcription.
		Assert.Equal(SettingsDefaults.Speech.DefaultServiceBaseDomain, entry.BaseDomain);
		Assert.Equal(SettingsDefaults.Speech.DefaultServiceModelId, entry.ModelId);
		// The boxes on screen are bound to these, so they must hear about the change.
		Assert.Contains(nameof(SpeechServiceEntry.BaseDomain), changed);
		Assert.Contains(nameof(SpeechServiceEntry.ModelId), changed);
	}

	[Fact]
	public void SwitchingToOpenAiKeepsAModelTheUserTyped()
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings
		{
			Provider = SpeechToTextProviders.Microsoft,
			BaseDomain = "https://proxy.example.com/",
			ModelId = "gpt-4o-transcribe",
		});

		entry.Provider = SpeechToTextProviders.OpenAi;

		Assert.Equal("https://proxy.example.com/", entry.BaseDomain);
		Assert.Equal("gpt-4o-transcribe", entry.ModelId);
	}

	[Theory]
	[InlineData("https://api.openai.com")]
	[InlineData(" HTTPS://API.OPENAI.COM/ ")]
	public void TheOpenAiAddressIsClearedWithOrWithoutItsTrailingSlash(string baseDomain)
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings { BaseDomain = baseDomain });

		entry.Provider = SpeechToTextProviders.Microsoft;

		Assert.Equal(string.Empty, entry.BaseDomain);
	}

	[Fact]
	public void SwitchingToMicrosoftKeepsValuesTheUserTyped()
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings
		{
			Provider = SpeechToTextProviders.OpenAi,
			BaseDomain = "https://myresource.cognitiveservices.azure.com",
			ModelId = "MAI-Transcribe-2",
		});

		entry.Provider = SpeechToTextProviders.Microsoft;

		Assert.Equal("https://myresource.cognitiveservices.azure.com", entry.BaseDomain);
		Assert.Equal("MAI-Transcribe-2", entry.ModelId);
	}

	[Fact]
	public void SwitchingToDeepgramLeavesTheAddressAndModelAlone()
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings
		{
			Provider = SpeechToTextProviders.OpenAi,
			BaseDomain = SettingsDefaults.Speech.DefaultServiceBaseDomain,
			ModelId = SettingsDefaults.Speech.DefaultServiceModelId,
		});

		entry.Provider = SpeechToTextProviders.Deepgram;

		Assert.Equal(SettingsDefaults.Speech.DefaultServiceBaseDomain, entry.BaseDomain);
		Assert.Equal(SettingsDefaults.Speech.DefaultServiceModelId, entry.ModelId);
	}

	// --- The OpenAI default prompt (issue #465) ---

	[Theory]
	[InlineData(SpeechToTextProviders.Deepgram)]
	[InlineData(SpeechToTextProviders.Microsoft)]
	public void SwitchingToAKeytermProviderClearsTheOpenAiDefaultPrompt(SpeechToTextProviders provider)
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings
		{
			Provider = SpeechToTextProviders.OpenAi,
			SpeechToTextPrompt = SettingsDefaults.Speech.DefaultServicePrompt + "  ",
		});
		var changed = new List<string?>();
		entry.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		entry.Provider = provider;

		Assert.Equal(string.Empty, entry.SpeechToTextPrompt);
		Assert.Contains(nameof(SpeechServiceEntry.SpeechToTextPrompt), changed);
	}

	[Theory]
	[InlineData(SpeechToTextProviders.Deepgram)]
	[InlineData(SpeechToTextProviders.Microsoft)]
	public void SwitchingToAKeytermProviderKeepsAPromptTheUserTyped(SpeechToTextProviders provider)
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings
		{
			Provider = SpeechToTextProviders.OpenAi,
			SpeechToTextPrompt = "Adrienne, Kobus, Mutation",
		});

		entry.Provider = provider;

		Assert.Equal("Adrienne, Kobus, Mutation", entry.SpeechToTextPrompt);
	}

	[Fact]
	public void SwitchingToOpenAiLeavesThePromptAlone()
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings
		{
			Provider = SpeechToTextProviders.Deepgram,
			SpeechToTextPrompt = SettingsDefaults.Speech.DefaultServicePrompt,
		});

		entry.Provider = SpeechToTextProviders.OpenAi;

		Assert.Equal(SettingsDefaults.Speech.DefaultServicePrompt, entry.SpeechToTextPrompt);
	}

	[Fact]
	public void SwitchingToOpenAiDoesNotRefillAnEmptyPrompt()
	{
		var entry = new SpeechServiceEntry(new SpeechToTextServiceSettings
		{
			Provider = SpeechToTextProviders.Microsoft,
			SpeechToTextPrompt = string.Empty,
		});

		entry.Provider = SpeechToTextProviders.OpenAi;

		Assert.Equal(string.Empty, entry.SpeechToTextPrompt);
	}

	// --- Missing key at startup ---

	private static Settings WithMicrosoftService(string? centralKey, string? serviceKey) =>
		new()
		{
			ApiKeys = new ApiKeys { MicrosoftApiKey = centralKey },
			SpeechToTextSettings = new SpeechToTextSettings
			{
				Services = new[]
				{
					new SpeechToTextServiceSettings
					{
						Name = "MAI dictation",
						Provider = SpeechToTextProviders.Microsoft,
						ApiKey = serviceKey,
					},
				},
			},
		};

	[Theory]
	[InlineData(SettingsDefaults.PlaceholderValue, null)]
	[InlineData("", null)]
	[InlineData(null, "  ")]
	[InlineData(SettingsDefaults.PlaceholderValue, SettingsDefaults.PlaceholderValue)]
	public void AMicrosoftServiceWithNoUsableKeyIsNamedInTheWarning(string? centralKey, string? serviceKey)
	{
		var missing = SpeechServiceApiKeys.ServicesMissingKey(WithMicrosoftService(centralKey, serviceKey));

		Assert.Equal(new[] { "MAI dictation" }, missing);
	}

	[Theory]
	[InlineData(AzureKey, null)]
	[InlineData(SettingsDefaults.PlaceholderValue, AzureKey)]
	[InlineData("", AzureKey)]
	public void AMicrosoftServiceWithACentralOrOwnKeyIsNotMissing(string? centralKey, string? serviceKey)
	{
		var missing = SpeechServiceApiKeys.ServicesMissingKey(WithMicrosoftService(centralKey, serviceKey));

		Assert.Empty(missing);
	}

	[Fact]
	public void TheServicesOwnKeyOverridesTheCentralKey()
	{
		Assert.Equal("own-key", SpeechServiceApiKeys.Resolve(AzureKey, " own-key "));
		Assert.Equal(AzureKey, SpeechServiceApiKeys.Resolve(AzureKey, SettingsDefaults.PlaceholderValue));
		Assert.Equal(string.Empty, SpeechServiceApiKeys.Resolve(SettingsDefaults.PlaceholderValue, null));
	}
}
