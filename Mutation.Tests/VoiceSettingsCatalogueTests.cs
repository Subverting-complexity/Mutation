using Mutation.Ui.Core.VoiceSettings;
using Newtonsoft.Json.Linq;

namespace Mutation.Tests;

/// <summary>
/// The two inputs the AI model receives: the catalogue of paths without values, and the
/// current values with their options and ranges (issue #476).
/// </summary>
public class VoiceSettingsCatalogueTests
{
	private readonly FakeLiveSettingChoices _live = new();

	[Theory]
	[InlineData("TextToSpeechSettings.Rate", 2)]
	[InlineData("SpeechToTextSettings.Services[1].ModelId", 3)]
	[InlineData(" LlmSettings . Prompts[0] . Hotkey ", 3)]
	public void APath_ParsesAndPrintsBack(string text, int segments)
	{
		Assert.True(SettingPath.TryParse(text, out var path));
		Assert.Equal(segments, path!.Segments.Count);
		Assert.Equal(text.Replace(" ", string.Empty), path.ToString());
	}

	[Theory]
	[InlineData("")]
	[InlineData("Text..Rate")]
	[InlineData("Services[")]
	[InlineData("Services[-1]")]
	[InlineData("Services[x]")]
	[InlineData("[0]")]
	[InlineData("Services]0[")]
	[InlineData("Text-Rate")]
	public void AMalformedPath_DoesNotParse(string text)
	{
		Assert.False(SettingPath.TryParse(text, out _));
	}

	[Fact]
	public void TheCatalogue_NamesNestedPaths_WithoutValues()
	{
		var settings = VoiceSettingsTestData.Create();
		var entries = Entries(VoiceSettingsPromptJson.Catalogue(settings));

		var rate = Assert.Single(entries, e => e.Value<string>("path") == "TextToSpeechSettings.Rate");
		Assert.Equal("number", rate.Value<string>("kind"));
		Assert.Null(rate["value"]);
		Assert.Contains(entries, e => e.Value<string>("path") == "AudioSettings.CustomBeepSettings.UseCustomBeeps");
	}

	[Fact]
	public void TheCatalogue_ShowsEachListItemsName_SoTheModelCanTellThemApart()
	{
		var settings = VoiceSettingsTestData.Create();
		var entries = Entries(VoiceSettingsPromptJson.Catalogue(settings));

		var deepgram = Assert.Single(entries, e => e.Value<string>("path") == "SpeechToTextSettings.Services[1]");
		Assert.Equal("Deepgram", deepgram.Value<string>("name"));

		var model = Assert.Single(entries, e => e.Value<string>("path") == "SpeechToTextSettings.Services[1].ModelId");
		Assert.Equal("Deepgram", model.Value<string>("item"));

		var list = Assert.Single(entries, e => e.Value<string>("path") == "LlmSettings.Prompts");
		Assert.Equal("list", list.Value<string>("kind"));
	}

	[Fact]
	public void CurrentValues_GiveTheValue_TheRange_AndWhetherItCanBeEmpty()
	{
		var settings = VoiceSettingsTestData.Create();
		var rate = Single(settings, "TextToSpeechSettings.Rate");

		Assert.Equal(8, rate.Value<int>("value"));
		Assert.Equal(-10, rate.Value<double>("minimum"));
		Assert.Equal(10, rate.Value<double>("maximum"));
		Assert.Null(rate["canBeEmpty"]);

		var pinned = Single(settings, "AudioSettings.PinnedCaptureLevel");
		Assert.Equal(JTokenType.Null, pinned["value"]!.Type);
		Assert.True(pinned.Value<bool>("canBeEmpty"));
	}

	[Theory]
	[InlineData("SpeechToTextSettings.ActiveSpeechToTextService", new[] { "OpenAI Whisper", "Deepgram" })]
	[InlineData("LlmSettings.Prompts[0].ModelName", new[] { "gpt-4.1", "claude-sonnet-4-6" })]
	[InlineData("MainWindowUiSettings.DictationInsertPreference", new[] { "DoNotInsert", "SendKeys", "Paste" })]
	[InlineData("AudioSettings.ActiveCaptureDeviceFullName", new[] { "Desk Microphone (USB)", "Headset Microphone (Jabra)" })]
	[InlineData("TextToSpeechSettings.VoiceName", new[] { "Microsoft Zira Desktop", "Microsoft David Desktop" })]
	[InlineData("LlmSettings.Prompts[0].ReasoningLevel", new[] { "Low", "Medium" })]
	[InlineData("SpeechToTextSettings.Services[0].Provider", new[] { "None", "OpenAi", "Deepgram", "Microsoft" })]
	public void EverySettingWithChoices_SendsItsCurrentOptions_InOrder(string path, string[] expected)
	{
		var settings = VoiceSettingsTestData.Create();

		var entry = Single(settings, path);

		Assert.Equal(expected, entry["options"]!.ToObject<string[]>()!);
	}

	[Fact]
	public void PlaybackSpeed_OffersTheSupportedSpeeds()
	{
		var entry = Single(VoiceSettingsTestData.Create(), "AudioSettings.PlaybackSpeed");

		var options = entry["options"]!.Values<string>().ToList();
		Assert.Contains("1.25", options);
		Assert.Equal(CognitiveSupport.PlaybackSpeedOptions.Speeds.Count, options.Count);
	}

	[Fact]
	public void AskingForAWholeListItem_GivesEachOfItsValues_OneByOne()
	{
		var settings = VoiceSettingsTestData.Create();

		var result = VoiceSettingsPromptJson.CurrentValues(settings, new[] { "SpeechToTextSettings.Services[1]" }, _live);
		var paths = Entries(result).Select(e => e.Value<string>("path")).ToList();

		Assert.Contains("SpeechToTextSettings.Services[1].ModelId", paths);
		Assert.Contains("SpeechToTextSettings.Services[1].TimeoutSeconds", paths);
		Assert.DoesNotContain("SpeechToTextSettings.Services[1].ApiKey", paths);
	}

	[Fact]
	public void AskingForAList_GivesItsItems_AndWhatANewItemHolds()
	{
		var settings = VoiceSettingsTestData.Create();

		var entry = Single(settings, "SpeechToTextSettings.Services");

		var items = (JArray)entry["items"]!;
		Assert.Equal("Deepgram", items[1].Value<string>("name"));

		var fields = ((JArray)entry["newItemFields"]!).Select(f => f.Value<string>("name")).ToList();
		Assert.Contains("Name", fields);
		Assert.Contains("Provider", fields);
		Assert.DoesNotContain("ApiKey", fields);
		Assert.DoesNotContain("BaseDomain", fields);
	}

	[Fact]
	public void AnUnknownPath_IsListedAsUnavailable()
	{
		var result = VoiceSettingsPromptJson.CurrentValues(VoiceSettingsTestData.Create(), new[] { "TextToSpeechSettings.Pitch" }, _live);

		var unavailable = Assert.Single((JArray)result["unavailable"]!);
		Assert.Contains("TextToSpeechSettings.Pitch", unavailable.Value<string>("reason"));
	}

	private JObject Single(CognitiveSupport.Settings settings, string path)
	{
		var result = VoiceSettingsPromptJson.CurrentValues(settings, new[] { path }, _live);
		return (JObject)Assert.Single(Entries(result), e => e.Value<string>("path") == path);
	}

	private static List<JObject> Entries(JObject result) =>
		((JArray)result["settings"]!).Cast<JObject>().ToList();
}
