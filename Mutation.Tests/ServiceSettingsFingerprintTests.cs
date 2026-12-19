using CognitiveSupport;

namespace Mutation.Tests;

// Issue #475: each fingerprint must change for every setting its service is built from, so
// a saved change reaches the service, and must not change for anything read at the moment
// of use, so typing a prompt never rebuilds the services.
public class ServiceSettingsFingerprintTests
{
	[Fact]
	public void SameSettings_GiveTheSameFingerprints()
	{
		Assert.Equal(ServiceSettingsFingerprint.Llm(Sample()), ServiceSettingsFingerprint.Llm(Sample()));
		Assert.Equal(ServiceSettingsFingerprint.Ocr(Sample()), ServiceSettingsFingerprint.Ocr(Sample()));
		Assert.Equal(ServiceSettingsFingerprint.SpeechToText(Sample()), ServiceSettingsFingerprint.SpeechToText(Sample()));
	}

	[Fact]
	public void MissingSections_DoNotThrow()
	{
		var empty = new Settings();

		Assert.NotEmpty(ServiceSettingsFingerprint.Llm(empty));
		Assert.NotEmpty(ServiceSettingsFingerprint.Ocr(empty));
		Assert.NotEmpty(ServiceSettingsFingerprint.SpeechToText(empty));
	}

	[Theory]
	[InlineData("openai key")]
	[InlineData("anthropic key")]
	[InlineData("llm timeout")]
	[InlineData("llm retry count")]
	[InlineData("model name")]
	[InlineData("model provider")]
	[InlineData("model temperature")]
	[InlineData("model reasoning levels")]
	[InlineData("model added")]
	[InlineData("model removed")]
	public void Llm_ChangesWith(string change)
	{
		AssertChanges(ServiceSettingsFingerprint.Llm, change);
	}

	[Theory]
	[InlineData("prompt content")]
	[InlineData("prompt added")]
	[InlineData("speech prompt")]
	[InlineData("deepgram key")]
	[InlineData("ocr key")]
	public void Llm_DoesNotChangeWith(string change)
	{
		AssertUnchanged(ServiceSettingsFingerprint.Llm, change);
	}

	[Theory]
	[InlineData("ocr key")]
	[InlineData("ocr endpoint")]
	[InlineData("ocr timeout")]
	public void Ocr_ChangesWith(string change)
	{
		AssertChanges(ServiceSettingsFingerprint.Ocr, change);
	}

	[Theory]
	[InlineData("ocr free tier")]
	[InlineData("ocr parallel requests")]
	[InlineData("openai key")]
	public void Ocr_DoesNotChangeWith(string change)
	{
		AssertUnchanged(ServiceSettingsFingerprint.Ocr, change);
	}

	[Theory]
	[InlineData("openai key")]
	[InlineData("deepgram key")]
	[InlineData("microsoft key")]
	[InlineData("service name")]
	[InlineData("service provider")]
	[InlineData("service key")]
	[InlineData("service base domain")]
	[InlineData("service model")]
	[InlineData("service timeout")]
	[InlineData("service added")]
	[InlineData("service removed")]
	[InlineData("services reordered")]
	public void SpeechToText_ChangesWith(string change)
	{
		AssertChanges(ServiceSettingsFingerprint.SpeechToText, change);
	}

	[Theory]
	[InlineData("speech prompt")]
	[InlineData("active speech service")]
	[InlineData("anthropic key")]
	[InlineData("model added")]
	public void SpeechToText_DoesNotChangeWith(string change)
	{
		AssertUnchanged(ServiceSettingsFingerprint.SpeechToText, change);
	}

	[Fact]
	public void SpeechToText_AValueContainingPunctuation_CannotMimicAnotherSplit()
	{
		// Two services named "a" and "b|c" must not look like "a|b" and "c".
		var first = Sample();
		first.SpeechToTextSettings!.Services![0].Name = "a";
		first.SpeechToTextSettings.Services[1].Name = "b\",\"c";
		var second = Sample();
		second.SpeechToTextSettings!.Services![0].Name = "a\",\"b";
		second.SpeechToTextSettings.Services[1].Name = "c";

		Assert.NotEqual(
			ServiceSettingsFingerprint.SpeechToText(first),
			ServiceSettingsFingerprint.SpeechToText(second));
	}

	private static void AssertChanges(Func<Settings, string> fingerprint, string change)
	{
		var settings = Sample();
		string before = fingerprint(settings);

		Apply(settings, change);

		Assert.NotEqual(before, fingerprint(settings));
	}

	private static void AssertUnchanged(Func<Settings, string> fingerprint, string change)
	{
		var settings = Sample();
		string before = fingerprint(settings);

		Apply(settings, change);

		Assert.Equal(before, fingerprint(settings));
	}

	private static void Apply(Settings s, string change)
	{
		var llm = s.LlmSettings!;
		var stt = s.SpeechToTextSettings!;
		var services = stt.Services!;
		var vision = s.AzureComputerVisionSettings!;
		switch (change)
		{
			case "openai key": s.ApiKeys!.OpenAiApiKey = "sk-new"; break;
			case "anthropic key": s.ApiKeys!.AnthropicApiKey = "sk-ant-new"; break;
			case "deepgram key": s.ApiKeys!.DeepgramApiKey = "dg-new"; break;
			case "microsoft key": s.ApiKeys!.MicrosoftApiKey = "ms-new"; break;
			case "llm timeout": llm.TimeoutSeconds = 120; break;
			case "llm retry count": llm.RetryCount = 5; break;
			case "model name": llm.Models[0].Name = "gpt-5"; break;
			case "model provider": llm.Models[0].Provider = LlmProvider.Anthropic; break;
			case "model temperature": llm.Models[0].CustomTemperature = 0.7m; break;
			case "model reasoning levels": llm.Models[0].ReasoningLevels.Add(ReasoningLevel.Off); break;
			case "model added": llm.Models.Add(new LlmModelConfig("claude-opus", LlmProvider.Anthropic)); break;
			case "model removed": llm.Models.RemoveAt(1); break;
			case "prompt content": llm.Prompts[0].Content = "Rewrite this politely."; break;
			case "prompt added": llm.Prompts.Add(new LlmSettings.LlmPrompt { Id = 2, Name = "New" }); break;
			case "ocr key": vision.ApiKey = "vision-new"; break;
			case "ocr endpoint": vision.Endpoint = "https://other.cognitiveservices.azure.com"; break;
			case "ocr timeout": vision.TimeoutSeconds = 30; break;
			case "ocr free tier": vision.UseFreeTier = !vision.UseFreeTier; break;
			case "ocr parallel requests": vision.MaxParallelRequests = 8; break;
			case "service name": services[0].Name = "Renamed"; break;
			case "service provider": services[0].Provider = SpeechToTextProviders.Microsoft; break;
			case "service key": services[0].ApiKey = "override"; break;
			case "service base domain": services[0].BaseDomain = "https://proxy.example.com/"; break;
			case "service model": services[0].ModelId = "whisper-2"; break;
			case "service timeout": services[0].TimeoutSeconds = 45; break;
			case "service added":
				stt.Services = services.Append(new SpeechToTextServiceSettings { Name = "Third", Provider = SpeechToTextProviders.OpenAi }).ToArray();
				break;
			case "service removed": stt.Services = services.Skip(1).ToArray(); break;
			case "services reordered": stt.Services = Enumerable.Reverse(services).ToArray(); break;
			case "speech prompt": services[0].SpeechToTextPrompt = "Names: Zinsser."; break;
			case "active speech service": stt.ActiveSpeechToTextService = services[1].Name; break;
			default: throw new ArgumentOutOfRangeException(nameof(change), change, "Unknown change.");
		}
	}

	private static Settings Sample()
	{
		var llm = new LlmSettings { TimeoutSeconds = 60, RetryCount = 3 };
		llm.Models.Add(new LlmModelConfig("gpt-4.1", LlmProvider.OpenAI));
		llm.Models.Add(new LlmModelConfig("claude-sonnet-4-6", LlmProvider.Anthropic));
		llm.Prompts.Add(new LlmSettings.LlmPrompt { Id = 1, Name = "Tidy", Content = "Tidy this." });

		return new Settings
		{
			ApiKeys = new ApiKeys
			{
				OpenAiApiKey = "sk-openai",
				AnthropicApiKey = "sk-ant",
				DeepgramApiKey = "dg",
				MicrosoftApiKey = "ms",
			},
			LlmSettings = llm,
			AzureComputerVisionSettings = new AzureComputerVisionSettings
			{
				ApiKey = "vision",
				Endpoint = "https://vision.cognitiveservices.azure.com",
				TimeoutSeconds = 10,
			},
			SpeechToTextSettings = new SpeechToTextSettings
			{
				ActiveSpeechToTextService = "Whisper",
				Services =
				[
					new SpeechToTextServiceSettings
					{
						Name = "Whisper",
						Provider = SpeechToTextProviders.OpenAi,
						BaseDomain = "https://api.openai.com/",
						ModelId = "whisper-1",
						SpeechToTextPrompt = "Hello.",
						TimeoutSeconds = 10,
					},
					new SpeechToTextServiceSettings
					{
						Name = "Deepgram",
						Provider = SpeechToTextProviders.Deepgram,
						ModelId = "nova-3",
						TimeoutSeconds = 10,
					},
				],
			},
		};
	}
}
