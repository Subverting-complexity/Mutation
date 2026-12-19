using CognitiveSupport;
using Mutation.Ui.Core.VoiceSettings;
using Newtonsoft.Json.Linq;

namespace Mutation.Tests;

/// <summary>
/// What each accepted change shows as a row of the confirmation window (issue #477): a
/// label, the setting path, the value now on the left and the value after the change on the
/// right, with "New item" and "Item removed" for list items, and never a denied value.
/// </summary>
public class VoiceSettingsConfirmationRowTests
{
	private readonly FakeLiveSettingChoices _live = new();
	private readonly Settings _settings = VoiceSettingsTestData.Create();

	[Fact]
	public void ASetValue_ShowsItsLabel_Path_AndBothValues()
	{
		var row = Single(Set("TextToSpeechSettings.Rate", 5));

		Assert.Equal("Rate", row.Label);
		Assert.Equal("TextToSpeechSettings.Rate", row.Path);
		Assert.Equal("8", row.CurrentValue);
		Assert.Equal("5", row.NewValue);
	}

	[Fact]
	public void AValueInsideAListItem_NamesTheItemInItsLabel()
	{
		var row = Single(Set("SpeechToTextSettings.Services[1].ModelId", "nova-2"));

		Assert.Equal("Model id for the speech service \"Deepgram\"", row.Label);
		Assert.Equal("SpeechToTextSettings.Services[1].ModelId", row.Path);
		Assert.Equal("nova-3", row.CurrentValue);
		Assert.Equal("nova-2", row.NewValue);
	}

	[Fact]
	public void TextIsShownAsItIs_WithoutQuotationMarks_AndWithItsLineBreaks()
	{
		string longer = "Summarise this." + Environment.NewLine + "Keep it to three points.";

		var row = Single(Set("LlmSettings.Prompts[0].Content", longer));

		Assert.Equal("Summarise this.", row.CurrentValue);
		Assert.Equal(longer, row.NewValue);
	}

	[Fact]
	public void AYesNoSetting_ShowsOnAndOff()
	{
		var row = Single(Set("LlmSettings.Prompts[0].AutoRun", true));

		Assert.Equal(SettingValueText.Off, row.CurrentValue);
		Assert.Equal(SettingValueText.On, row.NewValue);
	}

	[Fact]
	public void ClearingAnOptionalValue_ShowsEmpty()
	{
		var row = Single(Set("SpeechToTextSettings.HoldToDictateHotKey", null));

		Assert.Equal(SettingValueText.Empty, row.NewValue);
	}

	[Fact]
	public void AnAddedItem_ShowsNewItemOnTheLeft_AndItsSettingsOnTheRight()
	{
		var row = Single(new ProposedSettingChange(SettingOperation.Add, "LlmSettings.Prompts", new JObject
		{
			["Name"] = "Proofread",
			["Content"] = "Fix the spelling.",
		}));

		Assert.Equal("New prompt \"Proofread\"", row.Label);
		Assert.Equal("LlmSettings.Prompts", row.Path);
		Assert.Equal(SettingChangeRowText.NewItem, row.CurrentValue);
		Assert.Equal("Name: Proofread" + Environment.NewLine + "Content: Fix the spelling.", row.NewValue);
	}

	[Fact]
	public void AnAddedItemWithNoName_IsLabelledByItsKind()
	{
		var row = Single(new ProposedSettingChange(SettingOperation.Add, "IntervalTimers", new JObject
		{
			["IntervalMinutes"] = 45,
		}));

		Assert.StartsWith("New ", row.Label);
		Assert.DoesNotContain("\"", row.Label);
		Assert.Equal("Interval minutes: 45", row.NewValue);
	}

	[Fact]
	public void ARemovedItem_ShowsItsSettingsOnTheLeft_AndItemRemovedOnTheRight()
	{
		var row = Single(new ProposedSettingChange(SettingOperation.Remove, "LlmSettings.Prompts[0]"));

		Assert.Equal("Prompt \"Summarise\"", row.Label);
		Assert.Equal("LlmSettings.Prompts[0]", row.Path);
		Assert.Contains("Name: Summarise", row.CurrentValue);
		Assert.Contains("Content: Summarise this.", row.CurrentValue);
		Assert.Equal(SettingChangeRowText.ItemRemoved, row.NewValue);
	}

	[Fact]
	public void ARemovedSpeechService_NeverShowsItsKeyOrAddress()
	{
		var row = Single(new ProposedSettingChange(SettingOperation.Remove, "SpeechToTextSettings.Services[0]"));

		Assert.Contains("Name: OpenAI Whisper", row.CurrentValue);
		foreach (string secret in VoiceSettingsTestData.Secrets)
			Assert.DoesNotContain(secret, row.CurrentValue);
	}

	[Fact]
	public void TheSummaryStaysAsTheEngineWroteIt()
	{
		var row = Single(Set("TextToSpeechSettings.Rate", 5));

		Assert.Equal("Change the rate from 8 to 5.", row.Summary);
	}

	[Theory]
	[InlineData(null, "Empty")]
	[InlineData("", "Empty")]
	[InlineData("plain", "plain")]
	[InlineData(false, "Off")]
	[InlineData(1.5, "1.5")]
	public void SettingValueText_WritesEachKindOfValue(object? value, string expected)
	{
		Assert.Equal(expected, SettingValueText.Of(value));
	}

	[Fact]
	public void SettingValueText_WritesAListWithCommas_AndAnEmptyListAsNone()
	{
		Assert.Equal("Low, High", SettingValueText.Of(new List<ReasoningLevel> { ReasoningLevel.Low, ReasoningLevel.High }));
		Assert.Equal(SettingValueText.NoItems, SettingValueText.Of(new List<string>()));
	}

	private AcceptedSettingChange Single(ProposedSettingChange change)
	{
		var review = new VoiceSettingsChangeReviewer(_live).Review(_settings, new ProposedChangeSet(new[] { change }, Array.Empty<string>()));
		Assert.Empty(review.Information);
		return Assert.Single(review.Accepted);
	}

	private static ProposedSettingChange Set(string path, object? value) =>
		new(SettingOperation.Set, path, value is null ? JValue.CreateNull() : JToken.FromObject(value));
}
