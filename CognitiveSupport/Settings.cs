using System;
using System.Drawing;
using CognitiveSupport.VoiceSettings;

namespace CognitiveSupport;

public class Settings
{
	public AudioSettings? AudioSettings { get; set; }
	public AzureComputerVisionSettings? AzureComputerVisionSettings { get; set; }
        public SpeechToTextSettings? SpeechToTextSettings { get; set; }
	[VoiceDenied(VoiceDeniedAttribute.ApiKeyReason)]
	public ApiKeys? ApiKeys { get; set; }
	public LlmSettings? LlmSettings { get; set; }
	public TextToSpeechSettings? TextToSpeechSettings { get; set; }

	public List<TranscriptFormatRule> TranscriptFormatRules { get; set; } = new List<TranscriptFormatRule>();

	public MainWindowUiSettings MainWindowUiSettings { get; set; } = new MainWindowUiSettings();

	public HotKeyRouterSettings HotKeyRouterSettings { get; set; } = new HotKeyRouterSettings();

	// Interval timers, in the order the user set them (issue #456).
	public List<IntervalTimerSettings> IntervalTimers { get; set; } = new List<IntervalTimerSettings>();

	public Settings()
	{
	}
}

public class AudioSettings
{
	private CustomBeepSettingsData? customBeepSettings;

	[SettingRange(0, 30)]
	public double RecordingBoostDb { get; set; } = 0;

	[VoiceChoices(VoiceChoiceSource.Microphones)]
	public string? ActiveCaptureDeviceFullName { get; set; }
	[HotkeySetting]
	public string? MicrophoneToggleMuteHotKey { get; set; }
        // Allows users to disable microphone visualization to save CPU
        public bool EnableMicrophoneVisualization { get; set; } = true;

        // User-pinned Windows capture level (0–100) for the active microphone. When set,
        // Mutation re-asserts this level on record/dictate, mic selection, and app startup
        // so it stays consistent regardless of what other apps do. null means pinning is
        // disabled ("don't manage the level").
        [SettingRange(0, 100)]
        public int? PinnedCaptureLevel { get; set; }

	// Playback speed multiplier for the recorded-audio file player (1.0 = normal).
	// Restored on launch and snapped to the nearest supported speed on load. Pitch
	// is preserved at every speed. See PlaybackSpeedOptions for the allowed values.
	[VoiceChoices(VoiceChoiceSource.PlaybackSpeeds)]
	public double PlaybackSpeed { get; set; } = PlaybackSpeedOptions.Default;
	public CustomBeepSettingsData? CustomBeepSettings { get => customBeepSettings; set => customBeepSettings = value; }

	public AudioSettings() { }

	public AudioSettings(string? microphoneToggleMuteHotKey)
	{
		MicrophoneToggleMuteHotKey = microphoneToggleMuteHotKey;
	}

	public class CustomBeepSettingsData
	{
		public bool UseCustomBeeps { get; set; } = false;
		public string? BeepSuccessFile { get; set; }
		public string? BeepFailureFile { get; set; }
		public string? BeepStartFile { get; set; }
		public string? BeepEndFile { get; set; }
		public string? BeepMuteFile { get; set; }
		public string? BeepUnmuteFile { get; set; }

		// Relative paths resolve against the executable directory; UNC paths are rejected.
		// See AudioFilePathResolver.
		public string ResolveAudioFilePath(string path) => AudioFilePathResolver.Resolve(path);
	}
}

public class MainWindowUiSettings
{
        [VoiceDenied(VoiceDeniedAttribute.WindowReason)]
        public Point WindowLocation { get; set; }
        [VoiceDenied(VoiceDeniedAttribute.WindowReason)]
        public Size WindowSize { get; set; }
        [SettingRange(1, 100)]
        public int MaxTextBoxLineCount { get; set; } = 5;
        [VoiceChoices(VoiceChoiceSource.DictationInsertOptions)]
        public string? DictationInsertPreference { get; set; } = "Paste";

        public MainWindowUiSettings()
        {
        }

        public MainWindowUiSettings(Point windowLocation, Size windowSize, int maxTextBoxLineCount = 5, string? dictationInsertPreference = "Paste")
        {
                WindowLocation = windowLocation;
                WindowSize = windowSize;
                MaxTextBoxLineCount = maxTextBoxLineCount;
                DictationInsertPreference = dictationInsertPreference;
        }
}

public class AzureComputerVisionSettings
{
	public bool InvertScreenshot { get; set; }
	[HotkeySetting]
	public string? ScreenshotHotKey { get; set; }
	[HotkeySetting]
	public string? ScreenshotOcrHotKey { get; set; }
	[HotkeySetting]
	public string? ScreenshotLeftToRightTopToBottomOcrHotKey { get; set; }
	[HotkeySetting]
	public string? OcrHotKey { get; set; }
	[HotkeySetting]
	public string? OcrLeftToRightTopToBottomHotKey { get; set; }

	// If this is not null, this hotkey will be sent to the system after an OCR operation completes.
	[HotkeySetting(Registers = false)]
	public string? SendHotkeyAfterOcrOperation { get; set; }

	// Pastes the recognised text into whatever application had the keyboard, the way the
	// dictation "Paste into 3rd party application" preference does. Sent just before
	// SendHotkeyAfterOcrOperation, so a screen-reader command configured there reads the
	// text where it landed. On by default; a settings file written before this existed has
	// no such key, and keeping the initializer is what turns it on for those files too.
	public bool PasteOcrTextIntoActiveApplication { get; set; } = true;

	// Moves the mouse pointer one pixel back and forth at both ends of a capture: once the
	// overlay has opened and taken focus, and again once the capture is over and the previous
	// application has the keyboard back. ZoomText follows the keyboard caret as well as the
	// mouse, so each of those focus changes can pull the magnified view away from the pointer —
	// to the top-left corner as the overlay opens, and to a flashing caret in the application
	// underneath as it closes. The view comes back to the mouse as soon as the mouse moves, and
	// the pointer is otherwise held perfectly still, which gives a magnifier no reason to. Off
	// unless asked for: it is a workaround for one magnifier's behaviour, and it moves the
	// pointer on purpose. Renamed from NudgePointerAfterCapture when it grew the second moment;
	// SettingsManager carries the old key across.
	public bool NudgePointerDuringCapture { get; set; } = false;

	// How long between one one-pixel move and the next, and how long each wiggle keeps going for.
	// Both are clamped on load, to the ranges below.
	[SettingRange(MinPointerNudgeIntervalMilliseconds, MaxPointerNudgeIntervalMilliseconds)]
	public int PointerNudgeIntervalMilliseconds { get; set; } = DefaultPointerNudgeIntervalMilliseconds;
	[SettingRange(MinPointerNudgeDurationMilliseconds, MaxPointerNudgeDurationMilliseconds)]
	public int PointerNudgeDurationMilliseconds { get; set; } = DefaultPointerNudgeDurationMilliseconds;

	// How far each move goes, out and back. One pixel is enough for a magnifier that watches the
	// mouse through the input stream at all, and the movement is meant to be barely visible; the
	// setting is here for one that filters small movements as jitter, so that costs a change of
	// number rather than a new build.
	[SettingRange(MinPointerNudgeDistancePixels, MaxPointerNudgeDistancePixels)]
	public int PointerNudgeDistancePixels { get; set; } = DefaultPointerNudgeDistancePixels;

	public const int DefaultPointerNudgeIntervalMilliseconds = 50;
	public const int MinPointerNudgeIntervalMilliseconds = 10;
	public const int MaxPointerNudgeIntervalMilliseconds = 500;

	public const int DefaultPointerNudgeDistancePixels = 1;
	public const int MinPointerNudgeDistancePixels = 1;
	public const int MaxPointerNudgeDistancePixels = 64;

	// How long to keep the mouse pointer on the spot the capture left it, after the capture is
	// over. A magnifier that follows the keyboard caret moves the pointer to it once the previous
	// application has focus again, which is later than the two restores the capture itself does,
	// so without this the pointer ends up in a text box the user was never pointing at. The watch
	// stands down the instant real mouse input arrives, so it never argues with a hand on the
	// mouse. Zero switches it off.
	[SettingRange(MinPointerHoldMilliseconds, MaxPointerHoldMilliseconds)]
	public int PointerHoldMilliseconds { get; set; } = DefaultPointerHoldMilliseconds;

	public const int DefaultPointerHoldMilliseconds = 1500;
	public const int MinPointerHoldMilliseconds = 0;
	public const int MaxPointerHoldMilliseconds = 10000;

	// Short on purpose. It runs twice per capture now, once at each end, and a wiggle the user
	// has to wait out is worse than one they barely notice.
	public const int DefaultPointerNudgeDurationMilliseconds = 200;
	public const int MinPointerNudgeDurationMilliseconds = 50;
	public const int MaxPointerNudgeDurationMilliseconds = 5000;

	[VoiceDenied(VoiceDeniedAttribute.ApiKeyReason)]
	public string? ApiKey { get; set; }
	[VoiceDenied(VoiceDeniedAttribute.AddressReason)]
	public string? Endpoint { get; set; }
	[SettingRange(1, 600)]
	public int TimeoutSeconds { get; set; } = 10;
	public bool UseFreeTier { get; set; } = true;
	[SettingRange(1, 20)]
	public int FreeTierPageLimit { get; set; } = 2;
	[SettingRange(1, 20)]
	public int MaxParallelDocuments { get; set; } = 2;
	[SettingRange(1, 20)]
	public int MaxParallelRequests { get; set; } = 4;

	// Maximum size of a single file/page sent for OCR. Files larger than this are
	// skipped before the upload. null or <= 0 means no limit. Default 10 MB.
	[SettingRange(0, 500L * 1024 * 1024)]
	public long? MaxDocumentBytes { get; set; } = 10L * 1024 * 1024;

	public AzureComputerVisionSettings()
	{
	}
}

public class SpeechToTextSettings
{
        public string? TempDirectory { get; set; }
        [HotkeySetting]
        public string? SpeechToTextHotKey { get; set; }
        [HotkeySetting]
        public string? SpeechToTextWithLlmProcessingHotKey { get; set; }

	// Hold-to-talk shortcuts (issue #467): record only while the keys are held down. The
	// initializer is what a settings file without the key gets; a key the user cleared is
	// saved as null and stays null, which turns the shortcut off.
	public const string DefaultHoldToDictateHotKey = "ALT+E";
	public const string DefaultHoldToDictateWithLlmProcessingHotKey = "ALT+U";

	[HotkeySetting]
	public string? HoldToDictateHotKey { get; set; } = DefaultHoldToDictateHotKey;
	[HotkeySetting]
	public string? HoldToDictateWithLlmProcessingHotKey { get; set; } = DefaultHoldToDictateWithLlmProcessingHotKey;

	// The voice settings command (issue #478): hold it in the main window, say what to change,
	// and let go. It works only while the main window has focus, so it is not registered with
	// Windows. Like the hold shortcuts, a settings file without the key gets the default, and
	// a key the user cleared is saved as null, which turns the command off.
	public const string DefaultVoiceSettingsCommandHotKey = "ALT+A";

	[HotkeySetting(MainWindowOnly = true)]
	public string? VoiceSettingsCommandHotKey { get; set; } = DefaultVoiceSettingsCommandHotKey;

	// How long a hold recording keeps going after the keys are let go, so the last word is
	// not cut off. 0 stops at the release.
	public const int DefaultHoldReleaseDelayMilliseconds = 300;
	public const int MinHoldReleaseDelayMilliseconds = 0;
	public const int MaxHoldReleaseDelayMilliseconds = 2000;

	[SettingRange(MinHoldReleaseDelayMilliseconds, MaxHoldReleaseDelayMilliseconds)]
	public int HoldReleaseDelayMilliseconds { get; set; } = DefaultHoldReleaseDelayMilliseconds;

	// A hold shorter than this, from press to release, is an accidental tap and is thrown
	// away rather than transcribed. 0 keeps every hold.
	public const int DefaultHoldMinimumMilliseconds = 500;
	public const int MinHoldMinimumMilliseconds = 0;
	public const int MaxHoldMinimumMilliseconds = 5000;

	[SettingRange(MinHoldMinimumMilliseconds, MaxHoldMinimumMilliseconds)]
	public int HoldMinimumMilliseconds { get; set; } = DefaultHoldMinimumMilliseconds;

	// Applied on load and again before use, so a hand-edited value cannot make the delay
	// negative or hold a recording open for minutes after the keys are up.
	public static int ClampHoldReleaseDelay(int value) =>
		Math.Clamp(value, MinHoldReleaseDelayMilliseconds, MaxHoldReleaseDelayMilliseconds);

	public static int ClampHoldMinimum(int value) =>
		Math.Clamp(value, MinHoldMinimumMilliseconds, MaxHoldMinimumMilliseconds);

        // If this is not null, this hotkey will be sent to the system after a transcription operation completes.
        [HotkeySetting(Registers = false)]
        public string? SendHotkeyAfterTranscriptionOperation { get; set; }

        public SpeechToTextServiceSettings[]? Services { get; set; }
        [VoiceChoices(VoiceChoiceSource.SpeechServiceNames)]
        public string? ActiveSpeechToTextService { get; set; }

        [SettingRange(10, 7200)]
        public int FileTranscriptionTimeoutSeconds { get; set; } = 300;

        // Number of past speech-to-text recording sessions kept on disk. Once the count
        // exceeds this, cleanup deletes the oldest first (never the active recording).
        // Bounded to [MinRetainedSessions, MaxRetainedSessionsLimit]; a minimum of 1
        // guarantees the most recent recording is never deleted.
        public const int MinRetainedSessions = 1;
        public const int MaxRetainedSessionsLimit = 500;
        public const int DefaultMaxRetainedSessions = 10;

        [SettingRange(MinRetainedSessions, MaxRetainedSessionsLimit)]
        public int MaxRetainedSessions { get; set; } = DefaultMaxRetainedSessions;

        // Clamp a retained-session count into the supported range. Applied on load and at
        // cleanup time so a hand-edited JSON value outside the range cannot break cleanup.
        public static int ClampRetainedSessions(int value) =>
                Math.Clamp(value, MinRetainedSessions, MaxRetainedSessionsLimit);

        // Per-attempt timeout for the live record→transcribe path. Kept generous so the
        // first call after a reboot or app update can absorb cold-start latency (cold
        // DNS/TLS/cert-chain and cold JIT) without timing out and triggering retries.
        [SettingRange(10, 600)]
        public int LiveTranscriptionTimeoutSeconds { get; set; } = 60;

        // Strip silent gaps from recorded/imported audio before transcription.
        public bool EnableSilenceStripping { get; set; } = true;

        // RMS loudness floor (dBFS); audio at or below this counts as silence.
        [SettingRange(-60, -20)]
        public double SilenceThresholdDbFs { get; set; } = -40.0;

        // Inter-speech gaps longer than this are trimmed down to this length (seconds).
        [SettingRange(0, 5)]
        public double MinSilenceSeconds { get; set; } = 1.0;

        // Audio preserved on each side of speech to avoid clipping word edges (milliseconds).
        [SettingRange(0, 500)]
        public double SilenceGuardMilliseconds { get; set; } = 200.0;

	// Largest audio file sent in a single transcription request. Anything bigger is
	// split into chunks that are transcribed in order and stitched back together.
	//
	// The default sits just under OpenAI's 25 MB request limit; the margin absorbs the
	// multipart envelope and leaves room for a chunk that encodes slightly denser than
	// planned. 0 disables splitting entirely, so the whole file is always sent as-is.
	public const long DefaultMaxTranscriptionUploadBytes = 24L * 1024 * 1024;
	public const long MinTranscriptionUploadBytes = 1L * 1024 * 1024;
	public const long MaxTranscriptionUploadBytesLimit = 1000L * 1024 * 1024;

	[SettingRange(0, MaxTranscriptionUploadBytesLimit)]
	public long MaxTranscriptionUploadBytes { get; set; } = DefaultMaxTranscriptionUploadBytes;

	// Clamp an upload limit into the supported range. Applied on load and again before
	// use so a hand-edited JSON value cannot produce chunks no service would accept.
	// 0 or less is preserved as "no limit" rather than clamped up, matching the OCR cap.
	public static long ClampTranscriptionUploadBytes(long value) =>
		value <= 0 ? 0 : Math.Clamp(value, MinTranscriptionUploadBytes, MaxTranscriptionUploadBytesLimit);
}

public class SpeechToTextServiceSettings
{
	[VoiceItemName("speech service", Required = true)]
        public string? Name { get; set; }
	[VoiceAddOnly(VoiceAddOnlyAttribute.SpeechProviderReason)]
	public SpeechToTextProviders Provider { get; set; }
	[VoiceDenied(VoiceDeniedAttribute.ApiKeyReason)]
	public string? ApiKey { get; set; }
	[VoiceDenied(VoiceDeniedAttribute.AddressReason)]
	public string? BaseDomain { get; set; }
	public string? ModelId { get; set; }
	public string? SpeechToTextPrompt { get; set; }
	[SettingRange(1, 600)]
	public int TimeoutSeconds { get; set; } = 10;
}

// Central store for provider API keys. These are the primary keys used across the
// app (LLM, speech-to-text, etc.); they are not LLM-specific. A speech service's
// per-service ApiKey acts as an optional override that takes precedence when set.
public class ApiKeys
{
	[VoiceDenied(VoiceDeniedAttribute.ApiKeyReason)]
	public string? OpenAiApiKey { get; set; }
	[VoiceDenied(VoiceDeniedAttribute.ApiKeyReason)]
	public string? AnthropicApiKey { get; set; }
	[VoiceDenied(VoiceDeniedAttribute.ApiKeyReason)]
	public string? DeepgramApiKey { get; set; }
	// Key of an Azure Speech (Foundry) resource, sent as Ocp-Apim-Subscription-Key.
	[VoiceDenied(VoiceDeniedAttribute.ApiKeyReason)]
	public string? MicrosoftApiKey { get; set; }

	public ApiKeys()
	{
	}
}

public class LlmSettings
{
	public const string DefaultModel = "chat-latest";
	public const string DefaultSecondaryModel = "gpt-4.1";
	public const string DefaultAnthropicModel = "claude-sonnet-4-6";

	public List<LlmModelConfig> Models { get; set; }
	public List<LlmPrompt> Prompts { get; set; } = new List<LlmPrompt>();
	[SettingRange(5, 600)]
	public int TimeoutSeconds { get; set; } = 60;
	[SettingRange(0, 10)]
	public int RetryCount { get; set; } = 3;

	/// <summary>
	/// The AI model the voice settings command uses to work out a change (issue #478). Null,
	/// blank or a name no longer in <see cref="Models"/> means <see cref="DefaultModel"/>.
	/// </summary>
	[VoiceChoices(VoiceChoiceSource.ModelNames)]
	public string? SettingsCommandModelName { get; set; }


	public LlmSettings()
	{
		Models = new List<LlmModelConfig>();
		Prompts = new List<LlmPrompt>();
	}

	public class LlmPrompt
	{
		[VoiceDenied(VoiceDeniedAttribute.ManagedReason)]
		public int Id { get; set; }
		[VoiceItemName("prompt")]
		public string Name { get; set; } = "Untitled";
		public string Content { get; set; } = "";
		[HotkeySetting]
		public string? Hotkey { get; set; }
		public bool AutoRun { get; set; }
		[VoiceChoices(VoiceChoiceSource.ModelNames)]
		public string? ModelName { get; set; }

		/// <summary>
		/// Run this prompt's model at premium inference speed. Same model and same
		/// output quality, roughly twice the token price, so it is off by default and
		/// settings files written before this existed load as false.
		/// </summary>
		public bool FastMode { get; set; }

		/// <summary>
		/// How hard this prompt asks the model to think. New prompts start at Low. When the
		/// model does not have this level ticked, <see cref="ReasoningLevelResolver"/> picks
		/// the level that is actually sent.
		/// </summary>
		[VoiceChoices(VoiceChoiceSource.PromptReasoningLevels)]
		public ReasoningLevel ReasoningLevel { get; set; } = ReasoningLevel.Low;

		public LlmPrompt() { }
	}
}

public class TranscriptFormatRule
{
	[VoiceItemName("transcript formatting rule")]
	public string? Find { get; set; }
	public string? ReplaceWith { get; set; }
	public bool CaseSensitive { get; set; }
	public MatchTypeEnum MatchType { get; set; }

	public TranscriptFormatRule()
	{
	}

	public TranscriptFormatRule(string? find, string? replaceWith, bool caseSensitive, MatchTypeEnum matchType)
	{
		Find = find;
		ReplaceWith = replaceWith;
		CaseSensitive = caseSensitive;
		MatchType = matchType;
	}

	public enum MatchTypeEnum
	{
		Plain = 1,
		RegEx = 2,
		Smart = 3,
	}
}

public class TextToSpeechSettings
{
	[HotkeySetting]
	public string? SpeakClipboard { get; set; }
	[HotkeySetting]
	public string? SpeakSelectionHotKey { get; set; }
	[HotkeySetting]
	public string? RestartFromBeginningHotKey { get; set; }
	[HotkeySetting]
	public string? SkipSentenceBackwardHotKey { get; set; }
	[HotkeySetting]
	public string? SkipSentenceForwardHotKey { get; set; }
	[HotkeySetting]
	public string? SpeakToFileHotKey { get; set; }
	[HotkeySetting]
	public string? SpeakPositionHotKey { get; set; }

	// Toggles a true pause/resume of the current read, separate from Stop. Default
	// Ctrl+Shift+Space. One press freezes playback in place; the next resumes it.
	[HotkeySetting]
	public string? PauseResumeHotKey { get; set; }

	[SettingRange(-10, 10)]
	public int Rate { get; set; } = 8;
	[SettingRange(0, 100)]
	public int Volume { get; set; } = 100;
	public bool EnableSpeechPreprocessing { get; set; } = true;

	// Per-rule speech-preprocessing switches. Each gates one cleanup rule applied
	// before text is spoken; all default true so existing behaviour is unchanged.
	// The master EnableSpeechPreprocessing switch above gates all of them at once.
	public bool PreprocessRemoveCodeBlocks { get; set; } = true;
	public bool PreprocessStripBoldItalicCode { get; set; } = true;
	public bool PreprocessStripHeadingMarks { get; set; } = true;
	public bool PreprocessShortenWebLinks { get; set; } = true;
	public bool PreprocessStripBulletMarkers { get; set; } = true;
	public bool PreprocessExpandAbbreviations { get; set; } = true;
	public bool PreprocessNormaliseWhitespace { get; set; } = true;

	[VoiceChoices(VoiceChoiceSource.Voices)]
	public string? VoiceName { get; set; }

	// How long (milliseconds) after a sentence starts that a "skip backward" press
	// counts as "still at the start" and therefore steps to the previous sentence.
	// After this window a back-press restarts the current sentence (media-player
	// style). A larger value makes stepping back easier; a smaller value favours
	// re-reading the current sentence.
	[SettingRange(250, 5000)]
	public int SkipSentenceGraceWindowMs { get; set; } = 1500;

	// When resuming playback (pressing the speak hotkey again after a pause), rewind
	// this many words before where playback stopped so the listener regains context
	// of where they are. 0 resumes exactly where it stopped (no rewind).
	[SettingRange(0, 20)]
	public int ResumeRewindWordCount { get; set; } = 5;

	// When resuming after a Pause, rewind for context (by ResumeRewindWordCount words)
	// only if the pause lasted longer than this many seconds; a quicker pause resumes
	// seamlessly from the exact word. 0 means always rewind on resume, however brief
	// the pause.
	[SettingRange(0, 120)]
	public int ResumeRewindAfterPauseSeconds { get; set; } = 10;

	// Master on/off for the startup "Reading approximately N minutes" announcement.
	// Default true to preserve the previous behaviour.
	public bool AnnounceReadingTimeAtStart { get; set; } = true;

	// The startup announcement plays only when the estimated read time exceeds this
	// many minutes. Replaces the old hardcoded 5000-character cutoff.
	[SettingRange(0, 120)]
	public int AnnounceReadingTimeMinimumMinutes { get; set; } = 1;

	// Master on/off for the periodic progress announcements spoken while reading.
	public bool AnnounceProgressEnabled { get; set; } = true;

	// Announce progress at each multiple of this percentage (e.g. 25 -> 25/50/75%).
	[SettingRange(5, 50)]
	public int AnnounceProgressEveryPercent { get; set; } = 25;

	// Periodic progress is announced only when the estimated total read time exceeds
	// this many minutes; shorter reads stay silent.
	[SettingRange(0, 120)]
	public int AnnounceProgressMinimumMinutes { get; set; } = 2;

	public TextToSpeechSettings()
	{
	}

	public TextToSpeechSettings(string? speakClipboard)
	{
		SpeakClipboard = speakClipboard;
	}
}

public class HotKeyRouterSettings
{
	public List<HotKeyRouterMap> Mappings { get; set; } = new List<HotKeyRouterMap>();

	public HotKeyRouterSettings()
	{
	}

	public HotKeyRouterSettings(List<HotKeyRouterMap> mappings)
	{
		Mappings = mappings;
	}

	public class HotKeyRouterMap
	{
		[HotkeySetting]
		[VoiceItemName("hotkey route")]
		public string? FromHotKey { get; set; }
		[HotkeySetting(Registers = false, CheckClashes = false)]
		public string? ToHotKey { get; set; }

		// A half-finished mapping is a normal state, not a fault: the Hotkeys page
		// adds a blank row and lets the user fill in the two sides one at a time,
		// and the router simply treats an incomplete row as inactive. The
		// constructor used to throw on null anyway, which meant a settings file
		// with "FromHotKey": null took the whole load down with it — every other
		// setting lost to one unfinished mapping (issue #247). Null is accepted
		// here and repaired to blank on load.
		public HotKeyRouterMap()
		{
		}

		public HotKeyRouterMap(
			string? fromHotKey,
			string? toHotKey)
		{
			FromHotKey = fromHotKey;
			ToHotKey = toHotKey;
		}
	}
}
