using Mutation.Ui.Core.VoiceSettings;
using Newtonsoft.Json.Linq;

namespace Mutation.Tests;

/// <summary>
/// What a screen reader hears for the confirmation window's rows (issue #477): each change
/// row as one group with its label, both values and whether it is ticked, and each
/// information row with its reason.
/// </summary>
public class VoiceConfirmationTextTests
{
	private static readonly AcceptedSettingChange Rate = new(
		new ProposedSettingChange(SettingOperation.Set, "TextToSpeechSettings.Rate", new JValue(5)),
		"Change the rate from 8 to 5.", "Rate", "TextToSpeechSettings.Rate", "8", "5");

	[Fact]
	public void RowName_SaysTheLabel_BothValues_AndThatItIsTicked()
	{
		Assert.Equal("Rate. Current value: 8. New value: 5. Ticked.", VoiceConfirmationText.RowName(Rate, ticked: true));
	}

	[Fact]
	public void RowName_SaysWhenARowIsNotTicked()
	{
		Assert.EndsWith("New value: 5. Not ticked.", VoiceConfirmationText.RowName(Rate, ticked: false));
	}

	[Fact]
	public void RowName_ReadsAMultiLineValueOnOneLine()
	{
		var prompt = Rate with { CurrentValue = "Name: Summarise\r\nContent: Summarise this.", NewValue = SettingChangeRowText.ItemRemoved };

		Assert.Contains("Current value: Name: Summarise Content: Summarise this.. New value: Item removed.",
			VoiceConfirmationText.RowName(prompt, ticked: true));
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

	[Fact]
	public void InformationName_SaysTheRowChangesNothing_ThenTheReason()
	{
		Assert.Equal(
			"Not changed. You asked for the AirPods microphone, but no match was found",
			VoiceConfirmationText.InformationName("You asked for the AirPods microphone, but no match was found"));
	}

	[Fact]
	public void EachBoxIsNamedForItsRow()
	{
		Assert.Equal("Apply Rate", VoiceConfirmationText.TickBoxName(Rate));
		Assert.Equal("Current value of Rate", VoiceConfirmationText.CurrentBoxName(Rate));
		Assert.Equal("New value of Rate", VoiceConfirmationText.NewBoxName(Rate));
	}
}
