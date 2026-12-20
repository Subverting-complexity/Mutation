using System.Reflection;
using CognitiveSupport;
using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>
/// The Settings page each voice change names in its row (issue #490), so two settings with the
/// same name on different pages never sound the same.
/// </summary>
public class SettingSectionNameTests
{
	private readonly Settings _settings = VoiceSettingsTestData.Create();

	// Every top-level property of Settings must map to a page. A new section added without a
	// page here makes this fail, rather than quietly showing "Settings" in the window.
	public static TheoryData<string> TopLevelProperties()
	{
		var data = new TheoryData<string>();
		foreach (var property in typeof(Settings).GetProperties(BindingFlags.Public | BindingFlags.Instance))
			data.Add(property.Name);
		return data;
	}

	[Theory]
	[MemberData(nameof(TopLevelProperties))]
	public void EveryTopLevelSection_HasASettingsPage(string rootProperty)
	{
		Assert.NotEqual(SettingSectionName.Unknown, SettingSectionName.ForRoot(rootProperty));
	}

	[Theory]
	[InlineData("AudioSettings", "Audio")]
	[InlineData("AzureComputerVisionSettings", "Screen capture & OCR")]
	[InlineData("SpeechToTextSettings", "Speech to Text")]
	[InlineData("ApiKeys", "API keys")]
	[InlineData("LlmSettings", "AI assistance")]
	[InlineData("TextToSpeechSettings", "Text to Speech")]
	[InlineData("TranscriptFormatRules", "Transcript formatting")]
	[InlineData("MainWindowUiSettings", "Interface")]
	[InlineData("HotKeyRouterSettings", "Hotkeys")]
	[InlineData("IntervalTimers", "Timers")]
	public void EachSection_UsesTheTitleTheSettingsWindowShows(string rootProperty, string page)
	{
		Assert.Equal(page, SettingSectionName.ForRoot(rootProperty));
	}

	[Fact]
	public void AnUnknownSection_IsCalledSettings()
	{
		Assert.Equal("Settings", SettingSectionName.ForRoot("NoSuchSettings"));
	}

	[Theory]
	[InlineData("TextToSpeechSettings.Rate", "Text to Speech")]
	[InlineData("SpeechToTextSettings.Services[1].ModelId", "Speech to Text")]
	[InlineData("LlmSettings.Prompts[0].Content", "AI assistance")]
	[InlineData("AudioSettings.CustomBeepSettings.UseCustomBeeps", "Audio")]
	[InlineData("IntervalTimers[0].IntervalMinutes", "Timers")]
	public void ASetting_IsNamedAfterThePageItIsOn(string path, string page)
	{
		Assert.Equal(page, SettingSectionName.Of(Target(path)));
	}

	// A built-in shortcut is stored with its feature, but the Hotkeys page is where it is shown.
	[Fact]
	public void ABuiltInShortcut_IsOnTheHotkeysPage()
	{
		Assert.Equal("Hotkeys", SettingSectionName.Of(Target("SpeechToTextSettings.HoldToDictateHotKey")));
	}

	private SettingTarget Target(string path)
	{
		Assert.True(SettingPath.TryParse(path, out var parsed));
		var lookup = SettingLocator.Find(_settings, parsed!);
		return Assert.IsType<SettingTarget>(lookup.Target);
	}
}
