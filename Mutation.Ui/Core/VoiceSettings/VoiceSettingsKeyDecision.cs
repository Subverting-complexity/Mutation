namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>Where the voice settings command is, as far as a key press is concerned (issue #491).</summary>
internal enum VoiceSettingsPhase
{
	/// <summary>No command is being worked out or reviewed. Recording is handled by the hold rules.</summary>
	Idle,

	/// <summary>The AI model is working out the change. This is the step that can be cancelled.</summary>
	WorkingOut,

	/// <summary>The confirmation window is open.</summary>
	Confirming,
}

/// <summary>What a key press means for the voice settings command.</summary>
internal enum VoiceSettingsKeyAction
{
	/// <summary>Nothing for the command to do.</summary>
	Ignore,

	/// <summary>Start a new command: hold to record.</summary>
	Start,

	/// <summary>Cancel the AI step that is running. Nothing is changed.</summary>
	Cancel,

	/// <summary>Say that the last command is still busy.</summary>
	Busy,

	/// <summary>Say that a Mutation dialog must be closed first.</summary>
	DialogOpen,
}

/// <summary>
/// Decides what Escape or the voice settings shortcut does at each point of the command
/// (issue #491). Kept free of WinUI so every case can be tested.
/// <para>
/// <see cref="Handled"/> says whether the key must be marked handled. That matters as much as
/// the action. Escape is marked handled only while the AI step runs, so at any other time it
/// still reaches the control or dialog that uses it. And a key pressed while a dialog is open
/// is never marked handled, so a shortcut editor on the Hotkeys page that is recording the
/// same keys still gets them.
/// </para>
/// </summary>
internal readonly record struct VoiceSettingsKeyDecision(VoiceSettingsKeyAction Action, bool Handled)
{
	private static readonly VoiceSettingsKeyDecision NotOurs = new(VoiceSettingsKeyAction.Ignore, Handled: false);

	/// <param name="phase">Where the command is.</param>
	/// <param name="isEscape">True when the key is Escape with no modifiers.</param>
	/// <param name="matchesShortcut">True when the keys are the voice settings shortcut.</param>
	/// <param name="dialogOpen">True when a Mutation dialog, such as Settings, is open.</param>
	/// <param name="isRepeat">True when the key is held down and Windows repeats the press.</param>
	public static VoiceSettingsKeyDecision For(
		VoiceSettingsPhase phase,
		bool isEscape,
		bool matchesShortcut,
		bool dialogOpen,
		bool isRepeat)
	{
		if (!matchesShortcut && !isEscape)
			return NotOurs;

		if (dialogOpen)
		{
			// Escape belongs to the dialog: it closes it.
			if (!matchesShortcut || isRepeat)
				return NotOurs;
			return new(VoiceSettingsKeyAction.DialogOpen, Handled: false);
		}

		VoiceSettingsKeyDecision decision;
		if (matchesShortcut)
		{
			decision = phase switch
			{
				VoiceSettingsPhase.WorkingOut => new(VoiceSettingsKeyAction.Cancel, Handled: true),
				VoiceSettingsPhase.Confirming => new(VoiceSettingsKeyAction.Busy, Handled: true),
				_ => new(VoiceSettingsKeyAction.Start, Handled: true),
			};
		}
		else
		{
			if (phase != VoiceSettingsPhase.WorkingOut)
				return NotOurs;
			decision = new(VoiceSettingsKeyAction.Cancel, Handled: true);
		}

		// Holding the keys repeats the press. A repeat carries nothing new: the hold rules poll
		// the keys themselves, and answering a repeat would cancel or report "busy" again while
		// the user is still holding them. It stays handled, so it does not reach a control.
		return isRepeat ? decision with { Action = VoiceSettingsKeyAction.Ignore } : decision;
	}
}
