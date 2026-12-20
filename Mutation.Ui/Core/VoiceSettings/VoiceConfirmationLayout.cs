namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>The button Enter presses in the confirmation window.</summary>
internal enum VoiceConfirmationButton
{
	Apply,
	Close,
}

/// <summary>
/// Which buttons and headings the voice settings confirmation window shows, and what its
/// buttons say after their names (issue #490). Worked out here, away from the window, so
/// every state can be tested without a screen; the window only copies these values onto its
/// controls.
/// <list type="bullet">
/// <item>With changes to apply: <b>Apply changes</b> and <b>Reject</b>, Enter applies, and
/// Apply changes sums up the window in its description.</item>
/// <item>With nothing to apply: only <b>Close</b>, under the heading "Nothing in your request
/// can be changed", which Close also reads as its description.</item>
/// <item>After the settings changed while the window was open: only <b>Close</b>, and Enter
/// closes, because applying again could never succeed. The heading over the change rows is
/// hidden too, because it speaks of a button that is gone.</item>
/// </list>
/// </summary>
/// <param name="ApplyVisible">True when Apply changes is shown.</param>
/// <param name="RejectVisible">True when Reject is shown.</param>
/// <param name="CloseVisible">True when Close is shown.</param>
/// <param name="DefaultButton">The button that has focus on open and that Enter presses.</param>
/// <param name="ChangesHeadingVisible">True when the heading over the change rows is shown.</param>
/// <param name="NotChangedHeading">The heading over the rows that will not be applied.</param>
/// <param name="NotChangedHeadingVisible">True when that heading is shown.</param>
/// <param name="ApplyHelpText">What Apply changes says after its name.</param>
/// <param name="CloseHelpText">What Close says after its name. Empty when it says nothing more.</param>
internal sealed record VoiceConfirmationLayout(
	bool ApplyVisible,
	bool RejectVisible,
	bool CloseVisible,
	VoiceConfirmationButton DefaultButton,
	bool ChangesHeadingVisible,
	string NotChangedHeading,
	bool NotChangedHeadingVisible,
	string ApplyHelpText,
	string CloseHelpText)
{
	/// <param name="hasChanges">True when at least one change passed the checks.</param>
	/// <param name="tickedCount">How many change rows are ticked.</param>
	/// <param name="notChangedCount">How many parts of the request will not be applied.</param>
	/// <param name="settingsChangedMeanwhile">
	/// True after Apply changes failed because the settings changed after the voice command
	/// was checked.
	/// </param>
	public static VoiceConfirmationLayout For(bool hasChanges, int tickedCount, int notChangedCount, bool settingsChangedMeanwhile)
	{
		string applyHelp = VoiceConfirmationText.ApplyDescription(tickedCount, notChangedCount);

		if (!hasChanges)
		{
			return new VoiceConfirmationLayout(
				ApplyVisible: false,
				RejectVisible: false,
				CloseVisible: true,
				DefaultButton: VoiceConfirmationButton.Close,
				ChangesHeadingVisible: false,
				NotChangedHeading: VoiceConfirmationText.NothingCanChangeHeading,
				NotChangedHeadingVisible: true,
				ApplyHelpText: applyHelp,
				CloseHelpText: VoiceConfirmationText.NothingCanChangeHeading);
		}

		bool someNotChanged = notChangedCount > 0;
		if (settingsChangedMeanwhile)
		{
			return new VoiceConfirmationLayout(
				ApplyVisible: false,
				RejectVisible: false,
				CloseVisible: true,
				DefaultButton: VoiceConfirmationButton.Close,
				ChangesHeadingVisible: false,
				NotChangedHeading: VoiceConfirmationText.NotChangedHeading,
				NotChangedHeadingVisible: someNotChanged,
				ApplyHelpText: applyHelp,
				CloseHelpText: string.Empty);
		}

		return new VoiceConfirmationLayout(
			ApplyVisible: true,
			RejectVisible: true,
			CloseVisible: false,
			DefaultButton: VoiceConfirmationButton.Apply,
			ChangesHeadingVisible: true,
			NotChangedHeading: VoiceConfirmationText.NotChangedHeading,
			NotChangedHeadingVisible: someNotChanged,
			ApplyHelpText: applyHelp,
			CloseHelpText: string.Empty);
	}
}
