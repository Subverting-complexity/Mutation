using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>
/// What Escape and the voice settings shortcut do at each point of the command (issue #491).
/// Whether the key is marked handled matters as much as the action: Escape must still reach
/// other controls when nothing is running, and a shortcut editor recording the same keys in a
/// dialog must still get them.
/// </summary>
public class VoiceSettingsKeyDecisionTests
{
	[Theory]
	// phase, isEscape, matchesShortcut, dialogOpen, isRepeat, expected action, expected handled
	[InlineData("Idle", false, true, false, false, "Start", true)]
	[InlineData("WorkingOut", false, true, false, false, "Cancel", true)]
	[InlineData("WorkingOut", true, false, false, false, "Cancel", true)]
	[InlineData("Confirming", false, true, false, false, "Busy", true)]
	[InlineData("Idle", false, true, true, false, "DialogOpen", false)]
	[InlineData("WorkingOut", false, true, true, false, "DialogOpen", false)]
	[InlineData("Idle", true, false, false, false, "Ignore", false)]
	[InlineData("Confirming", true, false, false, false, "Ignore", false)]
	[InlineData("WorkingOut", true, false, true, false, "Ignore", false)]
	[InlineData("Idle", false, true, false, true, "Ignore", true)]
	[InlineData("WorkingOut", false, true, false, true, "Ignore", true)]
	[InlineData("WorkingOut", true, false, false, true, "Ignore", true)]
	[InlineData("Idle", false, true, true, true, "Ignore", false)]
	[InlineData("WorkingOut", false, false, false, false, "Ignore", false)]
	public void Decides_the_action_and_whether_the_key_is_handled(
		string phase, bool isEscape, bool matchesShortcut, bool dialogOpen, bool isRepeat,
		string expectedAction, bool expectedHandled)
	{
		// The phase and action are named, because the enums are internal to the app and a
		// public test method cannot take them.
		var decision = VoiceSettingsKeyDecision.For(
			Enum.Parse<VoiceSettingsPhase>(phase), isEscape, matchesShortcut, dialogOpen, isRepeat);

		Assert.Equal(Enum.Parse<VoiceSettingsKeyAction>(expectedAction), decision.Action);
		Assert.Equal(expectedHandled, decision.Handled);
	}

	[Fact]
	public void Pressing_the_shortcut_again_while_the_model_works_cancels_rather_than_reporting_busy()
	{
		var decision = VoiceSettingsKeyDecision.For(VoiceSettingsPhase.WorkingOut, isEscape: false, matchesShortcut: true, dialogOpen: false, isRepeat: false);

		Assert.Equal(VoiceSettingsKeyAction.Cancel, decision.Action);
	}

	[Fact]
	public void The_shortcut_in_an_open_dialog_is_never_marked_handled_so_a_shortcut_editor_still_gets_it()
	{
		foreach (VoiceSettingsPhase phase in Enum.GetValues<VoiceSettingsPhase>())
		{
			var decision = VoiceSettingsKeyDecision.For(phase, isEscape: false, matchesShortcut: true, dialogOpen: true, isRepeat: false);

			Assert.False(decision.Handled);
		}
	}
}
