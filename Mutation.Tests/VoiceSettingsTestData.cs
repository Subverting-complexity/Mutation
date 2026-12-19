using System.Drawing;
using CognitiveSupport;
using Mutation.Ui.Core;
using Mutation.Ui.Core.VoiceSettings;
using Mutation.Ui.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Mutation.Tests;

/// <summary>
/// A fully filled-in settings object for the voice settings engine tests (issue #476). Every
/// denied value is a distinctive string, so a test can search the text sent to the AI model
/// for it and know a match is a leak rather than a coincidence.
/// </summary>
internal static class VoiceSettingsTestData
{
	public const string OpenAiKey = "sk-voice-test-openai-1111";
	public const string AnthropicKey = "sk-ant-voice-test-2222";
	public const string DeepgramKey = "dg-voice-test-3333";
	public const string MicrosoftKey = "ms-voice-test-4444";
	public const string OcrKey = "ocr-voice-test-5555";
	public const string OcrEndpoint = "https://ocr-endpoint-voice-test.example/";
	public const string WhisperServiceKey = "svc-voice-test-6666";
	public const string DeepgramServiceKey = "svc-voice-test-7777";
	public const string WhisperBaseDomain = "https://whisper-domain-voice-test.example/";
	public const string DeepgramBaseDomain = "https://deepgram-domain-voice-test.example/";

	public static readonly string[] Secrets =
	{
		OpenAiKey, AnthropicKey, DeepgramKey, MicrosoftKey, OcrKey, OcrEndpoint,
		WhisperServiceKey, DeepgramServiceKey, WhisperBaseDomain, DeepgramBaseDomain,
	};

	public static Settings Create()
	{
		var settings = new Settings
		{
			AudioSettings = new AudioSettings { ActiveCaptureDeviceFullName = "Desk Microphone (USB)", CustomBeepSettings = new AudioSettings.CustomBeepSettingsData() },
			AzureComputerVisionSettings = new AzureComputerVisionSettings { ApiKey = OcrKey, Endpoint = OcrEndpoint },
			SpeechToTextSettings = new SpeechToTextSettings
			{
				TempDirectory = @"%USERPROFILE%\Mutation",
				ActiveSpeechToTextService = "Deepgram",
				Services = new[]
				{
					new SpeechToTextServiceSettings
					{
						Name = "OpenAI Whisper", Provider = SpeechToTextProviders.OpenAi, ModelId = "whisper-1",
						ApiKey = WhisperServiceKey, BaseDomain = WhisperBaseDomain,
					},
					new SpeechToTextServiceSettings
					{
						Name = "Deepgram", Provider = SpeechToTextProviders.Deepgram, ModelId = "nova-3",
						ApiKey = DeepgramServiceKey, BaseDomain = DeepgramBaseDomain,
					},
				},
			},
			ApiKeys = new ApiKeys
			{
				OpenAiApiKey = OpenAiKey, AnthropicApiKey = AnthropicKey,
				DeepgramApiKey = DeepgramKey, MicrosoftApiKey = MicrosoftKey,
			},
			LlmSettings = new LlmSettings
			{
				Models = new List<LlmModelConfig>
				{
					new("gpt-4.1", LlmProvider.OpenAI) { ReasoningLevels = new List<ReasoningLevel> { ReasoningLevel.Low, ReasoningLevel.Medium } },
					new("claude-sonnet-4-6", LlmProvider.Anthropic),
				},
				Prompts = new List<LlmSettings.LlmPrompt>
				{
					new() { Id = 1, Name = "Summarise", Content = "Summarise this.", ModelName = "gpt-4.1", Hotkey = "CTRL+ALT+S" },
					new() { Id = 2, Name = "Translate", Content = "Translate this.", ModelName = "claude-sonnet-4-6" },
				},
			},
			TextToSpeechSettings = new TextToSpeechSettings { VoiceName = "Microsoft Zira Desktop" },
			MainWindowUiSettings = new MainWindowUiSettings(new Point(31, 41), new Size(592, 653)),
			HotKeyRouterSettings = new HotKeyRouterSettings(new List<HotKeyRouterSettings.HotKeyRouterMap>
			{
				new("CTRL+ALT+R", "CTRL+C"),
			}),
			TranscriptFormatRules = new List<TranscriptFormatRule>
			{
				new("full stop", ".", false, TranscriptFormatRule.MatchTypeEnum.Plain),
			},
			IntervalTimers = new List<IntervalTimerSettings>
			{
				new() { Name = "Stretch", Enabled = true, IntervalMinutes = 30 },
			},
		};

		foreach (var spec in CoreHotkeys.All)
			spec.Setter(settings, spec.Default);

		return settings;
	}

	public static string Serialize(Settings settings) =>
		JsonConvert.SerializeObject(settings, Formatting.Indented, new StringEnumConverter());
}

/// <summary>The microphones and voices a running app would report, fixed for a test.</summary>
internal sealed class FakeLiveSettingChoices : ILiveSettingChoices
{
	public List<string> Microphones { get; } = new() { "Desk Microphone (USB)", "Headset Microphone (Jabra)" };

	public List<string> Voices { get; } = new() { "Microsoft Zira Desktop", "Microsoft David Desktop" };

	public IReadOnlyList<string> GetMicrophones() => Microphones;

	public IReadOnlyList<string> GetInstalledVoices() => Voices;
}

/// <summary>
/// Saves settings to a file the way the real manager does, without its side effects on the
/// error log's secret list, and counts the saves.
/// </summary>
internal sealed class FakeVoiceSettingsManager : ISettingsManager
{
	public FakeVoiceSettingsManager(string settingsFilePath)
	{
		SettingsFilePath = settingsFilePath;
	}

	public string SettingsFilePath { get; }

	public int Saves { get; private set; }

	public bool FailNextSave { get; set; }

	public void SaveSettingsToFile(Settings settings)
	{
		if (FailNextSave)
		{
			FailNextSave = false;
			throw new IOException("The disk is full.");
		}

		File.WriteAllText(SettingsFilePath, VoiceSettingsTestData.Serialize(settings));
		Saves++;
	}

	public void UpgradeSettings() => throw new NotSupportedException();

	public Settings LoadAndEnsureSettings() => throw new NotSupportedException();
}

/// <summary>A wall clock that only moves when a test moves it.</summary>
internal sealed class FixedWallClock : TimeProvider
{
	private DateTimeOffset _now;

	public FixedWallClock(DateTimeOffset start)
	{
		_now = start;
	}

	public override DateTimeOffset GetUtcNow() => _now;

	public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

	public void Advance(TimeSpan by) => _now += by;
}
