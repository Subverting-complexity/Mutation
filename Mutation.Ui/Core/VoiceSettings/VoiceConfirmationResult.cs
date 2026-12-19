namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>How the voice settings confirmation window closed (issues #477 and #478).</summary>
internal enum VoiceConfirmationResult
{
	/// <summary>The user accepted, and the ticked changes were applied.</summary>
	Applied,

	/// <summary>The user rejected the changes, with Reject, Escape or the close button.</summary>
	Rejected,

	/// <summary>The user pressed Accept with every row unticked, so nothing was applied.</summary>
	NothingTicked,

	/// <summary>There was nothing to apply, and the user closed the window.</summary>
	NothingToApply,
}

/// <summary>
/// What the main window says once the confirmation window has closed. Every way out is said
/// plainly, so a screen-reader user who presses Accept with nothing ticked hears that nothing
/// changed rather than silence that sounds like success.
/// </summary>
internal static class VoiceConfirmationResultText
{
	public static string StatusFor(VoiceConfirmationResult result) => result switch
	{
		VoiceConfirmationResult.Applied => VoiceSettingsMessages.Applied,
		VoiceConfirmationResult.NothingTicked => VoiceSettingsMessages.NothingTicked,
		VoiceConfirmationResult.NothingToApply => VoiceSettingsMessages.ClosedWithNothingToApply,
		_ => VoiceSettingsMessages.Rejected,
	};

	/// <summary>Only an applied change is good news; the rest are said as information.</summary>
	public static bool IsSuccess(VoiceConfirmationResult result) => result == VoiceConfirmationResult.Applied;
}
