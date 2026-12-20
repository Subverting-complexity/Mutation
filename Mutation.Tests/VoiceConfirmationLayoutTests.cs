using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>
/// Which buttons and headings the confirmation window shows in each state, and what its
/// buttons say after their names (issue #490).
/// </summary>
public class VoiceConfirmationLayoutTests
{
	[Fact]
	public void WithChanges_ApplyIsTheDefault_AndRejectIsOffered()
	{
		var layout = VoiceConfirmationLayout.For(hasChanges: true, tickedCount: 3, notChangedCount: 1, settingsChangedMeanwhile: false);

		Assert.True(layout.ApplyVisible);
		Assert.True(layout.RejectVisible);
		Assert.False(layout.CloseVisible);
		Assert.Equal(VoiceConfirmationButton.Apply, layout.DefaultButton);
		Assert.True(layout.ChangesHeadingVisible);
		Assert.Equal("Applies 3 ticked changes. 1 part was not changed. Press Tab to review.", layout.ApplyHelpText);
	}

	[Fact]
	public void WithChanges_TheNotChangedHeadingShows_OnlyWhenSomethingWasNotChanged()
	{
		var some = VoiceConfirmationLayout.For(true, 1, 2, false);
		var none = VoiceConfirmationLayout.For(true, 1, 0, false);

		Assert.True(some.NotChangedHeadingVisible);
		Assert.Equal("These parts were not changed", some.NotChangedHeading);
		Assert.False(none.NotChangedHeadingVisible);
	}

	[Fact]
	public void WithNoChanges_OnlyCloseIsOffered_UnderTheNothingCanChangeHeading()
	{
		var layout = VoiceConfirmationLayout.For(hasChanges: false, tickedCount: 0, notChangedCount: 2, settingsChangedMeanwhile: false);

		Assert.False(layout.ApplyVisible);
		Assert.False(layout.RejectVisible);
		Assert.True(layout.CloseVisible);
		Assert.Equal(VoiceConfirmationButton.Close, layout.DefaultButton);
		Assert.False(layout.ChangesHeadingVisible);
		Assert.True(layout.NotChangedHeadingVisible);
		Assert.Equal("Nothing in your request can be changed", layout.NotChangedHeading);
		Assert.Equal("Nothing in your request can be changed", layout.CloseHelpText);
	}

	[Fact]
	public void AfterTheSettingsChangedMeanwhile_OnlyCloseIsOffered_AndEnterCloses()
	{
		var layout = VoiceConfirmationLayout.For(hasChanges: true, tickedCount: 2, notChangedCount: 1, settingsChangedMeanwhile: true);

		Assert.False(layout.ApplyVisible);
		Assert.False(layout.RejectVisible);
		Assert.True(layout.CloseVisible);
		Assert.Equal(VoiceConfirmationButton.Close, layout.DefaultButton);
		// derived: the heading names Apply changes, which is gone.
		Assert.False(layout.ChangesHeadingVisible);
		Assert.True(layout.NotChangedHeadingVisible);
	}

	[Fact]
	public void WithChanges_CloseSaysNothingMore()
	{
		Assert.Equal(string.Empty, VoiceConfirmationLayout.For(true, 1, 0, false).CloseHelpText);
	}
}
