namespace Mutation.Ui.Core;

/// <summary>
/// What one press of a hold shortcut does.
/// </summary>
public enum HoldPressAction
{
	/// <summary>Nothing is running: start a hold recording.</summary>
	StartHold,

	/// <summary>Pressed again inside the release delay: keep the same recording going.</summary>
	ContinueRecording,

	/// <summary>A hold recording is already running; the press changes nothing.</summary>
	Ignore,

	/// <summary>
	/// Something else is running (a toggle recording, a transcription or an AI step): the
	/// press acts as a toggle press would, stopping or cancelling it.
	/// </summary>
	PassToToggle,
}
