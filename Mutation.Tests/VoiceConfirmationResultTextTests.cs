using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>
/// What the main window says when the confirmation window closes (issue #478). Every way out
/// is said, so pressing Accept with nothing ticked is never answered with silence.
/// </summary>
public class VoiceConfirmationResultTextTests
{
	[Fact]
	public void Accept_with_nothing_ticked_says_nothing_was_changed()
	{
		Assert.Equal(
			"No changes were ticked, so nothing was changed.",
			VoiceConfirmationResultText.StatusFor(VoiceConfirmationResult.NothingTicked));
		Assert.False(VoiceConfirmationResultText.IsSuccess(VoiceConfirmationResult.NothingTicked));
	}

	[Fact]
	public void An_applied_change_says_how_to_undo_it()
	{
		string said = VoiceConfirmationResultText.StatusFor(VoiceConfirmationResult.Applied);

		Assert.Contains("Undo last voice settings change", said);
		Assert.True(VoiceConfirmationResultText.IsSuccess(VoiceConfirmationResult.Applied));
	}

	// By name, because the result type is internal and a public test method cannot take it.
	[Theory]
	[InlineData(nameof(VoiceConfirmationResult.Rejected))]
	[InlineData(nameof(VoiceConfirmationResult.NothingToApply))]
	public void Every_other_way_out_says_nothing_was_changed(string name)
	{
		var result = Enum.Parse<VoiceConfirmationResult>(name);

		Assert.Contains("nothing was changed", VoiceConfirmationResultText.StatusFor(result), StringComparison.OrdinalIgnoreCase);
		Assert.False(VoiceConfirmationResultText.IsSuccess(result));
	}

	[Fact]
	public void The_undo_question_says_later_changes_and_API_keys_are_undone_too()
	{
		Assert.Contains("Settings window", VoiceSettingsMessages.UndoQuestion);
		Assert.Contains("API keys", VoiceSettingsMessages.UndoQuestion);
		Assert.Contains("after it is also undone", VoiceSettingsMessages.UndoQuestion);
	}
}
