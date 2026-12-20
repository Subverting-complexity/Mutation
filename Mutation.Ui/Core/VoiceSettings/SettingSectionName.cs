using System;
using System.Collections.Generic;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// The Settings window page a setting is shown on, named as the page list names it, for
/// example "AI assistance" or "Text to Speech" (issue #490). The confirmation window adds it
/// to each row, so two settings with the same name on different pages, such as the timeout
/// seconds of an AI model and of a speech service, never sound the same.
/// <para>
/// The titles are the ones <c>SettingsDialog.PopulateCategories</c> shows. A built-in
/// shortcut is shown on the Hotkeys page wherever its setting is stored, so it is named after
/// that page.
/// </para>
/// </summary>
internal static class SettingSectionName
{
	public const string Audio = "Audio";
	public const string ScreenCapture = "Screen capture & OCR";
	public const string SpeechToText = "Speech to Text";
	public const string ApiKeys = "API keys";
	public const string AiAssistance = "AI assistance";
	public const string TextToSpeech = "Text to Speech";
	public const string TranscriptFormatting = "Transcript formatting";
	public const string Interface = "Interface";
	public const string Hotkeys = "Hotkeys";
	public const string Timers = "Timers";

	/// <summary>Said for a setting whose page is not known, so a row never has an empty section.</summary>
	public const string Unknown = "Settings";

	// Keyed by the first step of the path: the property of Settings the setting lives under.
	private static readonly IReadOnlyDictionary<string, string> ByRoot = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["AudioSettings"] = Audio,
		["AzureComputerVisionSettings"] = ScreenCapture,
		["SpeechToTextSettings"] = SpeechToText,
		["ApiKeys"] = ApiKeys,
		["LlmSettings"] = AiAssistance,
		["TextToSpeechSettings"] = TextToSpeech,
		["TranscriptFormatRules"] = TranscriptFormatting,
		["MainWindowUiSettings"] = Interface,
		["HotKeyRouterSettings"] = Hotkeys,
		["IntervalTimers"] = Timers,
	};

	public static string Of(SettingTarget target)
	{
		ArgumentNullException.ThrowIfNull(target);
		if (SettingDisplayName.CoreHotkeyFor(target) is not null)
			return Hotkeys;
		return ForRoot(target.Path.Segments[0].Property);
	}

	/// <summary>The page for a top-level property of the settings, or "Settings" when it is not known.</summary>
	public static string ForRoot(string rootProperty) =>
		ByRoot.TryGetValue(rootProperty ?? string.Empty, out string? section) ? section : Unknown;
}
