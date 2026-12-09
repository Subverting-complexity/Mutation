namespace Mutation.Ui.Core;

/// <summary>
/// Where a hold-to-talk recording is, from the first press to the stop.
/// </summary>
public enum HoldToTalkPhase
{
	/// <summary>No hold recording is running.</summary>
	Idle,

	/// <summary>The shortcut is down and the recording waits for the microphone to be ready.</summary>
	WaitingForMicrophone,

	/// <summary>The shortcut is down and the recording runs (or is being opened).</summary>
	Holding,

	/// <summary>
	/// Every key is up and the release delay is running. The recording goes on until the
	/// delay ends, or until the shortcut is pressed again.
	/// </summary>
	ReleasePending,
}
