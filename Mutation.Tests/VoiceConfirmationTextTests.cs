using Mutation.Ui.Core.VoiceSettings;
using Newtonsoft.Json.Linq;

namespace Mutation.Tests;

/// <summary>
/// What a screen reader hears for the confirmation window's rows (issues #477 and #490):
/// each change row as one group with its label, its Settings page and both values, the
/// description of Apply changes, and each information row once, without its reason repeated.
/// </summary>
public class VoiceConfirmationTextTests
{
	private static readonly AcceptedSettingChange Rate = new(
		new ProposedSettingChange(SettingOperation.Set, "TextToSpeechSettings.Rate", new JValue(5)),
		"Change the rate from 8 to 5.", "Rate", "TextToSpeechSettings.Rate", "8", "5", "Text to Speech");

	[Fact]
	public void RowName_SaysTheLabel_ThePage_AndBothValues()
	{
		Assert.Equal("Rate (Text to Speech). Current value: 8. New value: 5.", VoiceConfirmationText.RowName(Rate));
	}

	// The tick box says its own state; saying it in the row's name too was said twice.
	[Fact]
	public void RowName_DoesNotSayWhetherTheRowIsTicked()
	{
		Assert.DoesNotContain("icked", VoiceConfirmationText.RowName(Rate));
	}

	[Fact]
	public void RowLabel_AddsThePageInBrackets()
	{
		var timeout = Rate with { Label = "Timeout seconds", Section = "AI assistance" };

		Assert.Equal("Timeout seconds (AI assistance)", VoiceConfirmationText.RowLabel(timeout));
	}

	[Fact]
	public void TwoSettingsWithTheSameName_OnDifferentPages_SoundDifferent()
	{
		var ai = Rate with { Label = "Timeout seconds", Section = "AI assistance" };
		var speech = Rate with { Label = "Timeout seconds", Section = "Speech to Text" };

		Assert.NotEqual(VoiceConfirmationText.RowName(ai), VoiceConfirmationText.RowName(speech));
		Assert.NotEqual(VoiceConfirmationText.TickBoxName(ai), VoiceConfirmationText.TickBoxName(speech));
	}

	[Fact]
	public void LocationLine_NamesThePage_ThenTheSetting()
	{
		Assert.Equal("Text to Speech, Rate", VoiceConfirmationText.LocationLine(Rate));
	}

	// derived: a row built without a page, as older tests do, still reads cleanly.
	[Fact]
	public void ARowWithNoPage_UsesItsLabelAlone()
	{
		var bare = Rate with { Section = "" };

		Assert.Equal("Rate", VoiceConfirmationText.RowLabel(bare));
		Assert.Equal("Rate", VoiceConfirmationText.LocationLine(bare));
	}

	[Fact]
	public void RowName_ReadsAMultiLineValueOnOneLine()
	{
		var prompt = Rate with { CurrentValue = "Name: Summarise\r\nContent: Summarise this.", NewValue = SettingChangeRowText.ItemRemoved };

		Assert.Contains("Current value: Name: Summarise Content: Summarise this.. New value: Item removed.",
			VoiceConfirmationText.RowName(prompt));
	}

	[Fact]
	public void Spoken_CutsALongValue_AndSaysTheRestIsInTheBox()
	{
		string spoken = VoiceConfirmationText.Spoken(new string('a', 500));

		Assert.StartsWith(new string('a', VoiceConfirmationText.MaxSpokenValueLength) + ", ", spoken);
		Assert.EndsWith(VoiceConfirmationText.SpokenValueCut, spoken);
	}

	[Fact]
	public void Spoken_LeavesAShortValueAlone()
	{
		Assert.Equal("Deepgram", VoiceConfirmationText.Spoken("Deepgram"));
	}

	// The reason is read from the Reason box; putting it in the row's name read it twice.
	[Fact]
	public void InformationName_SaysOnlyThatTheRowChangesNothing()
	{
		Assert.Equal("Not changed", VoiceConfirmationText.InformationName);
	}

	[Fact]
	public void EachBoxIsNamedForItsRow_WithThePage()
	{
		Assert.Equal("Apply Rate (Text to Speech)", VoiceConfirmationText.TickBoxName(Rate));
		Assert.Equal("Current value of Rate (Text to Speech)", VoiceConfirmationText.CurrentBoxName(Rate));
		Assert.Equal("New value of Rate (Text to Speech)", VoiceConfirmationText.NewBoxName(Rate));
	}

	[Fact]
	public void TheApplyButtonIsCalledApplyChanges()
	{
		Assert.Equal("Apply changes", VoiceConfirmationText.Apply);
	}

	[Theory]
	[InlineData(3, 1, "Applies 3 ticked changes. 1 part was not changed. Press Tab to review.")]
	[InlineData(1, 0, "Applies 1 ticked change. Press Tab to review.")]
	[InlineData(0, 2, "No changes are ticked, so nothing will be changed. 2 parts were not changed. Press Tab to review.")]
	[InlineData(2, 2, "Applies 2 ticked changes. 2 parts were not changed. Press Tab to review.")]
	[InlineData(0, 0, "No changes are ticked, so nothing will be changed. Press Tab to review.")]
	public void ApplyDescription_SumsUpTheWindow(int ticked, int notChanged, string expected)
	{
		Assert.Equal(expected, VoiceConfirmationText.ApplyDescription(ticked, notChanged));
	}
}
