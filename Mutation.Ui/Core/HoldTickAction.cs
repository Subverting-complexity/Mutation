namespace Mutation.Ui.Core;

/// <summary>
/// What one poll of a hold recording's keys calls for.
/// </summary>
public enum HoldTickAction
{
	/// <summary>Nothing to do yet.</summary>
	None,

	/// <summary>The keys were let go before the microphone was ready: start nothing.</summary>
	CancelMicrophoneWait,

	/// <summary>The keys were let go too soon to be a real hold: throw the recording away.</summary>
	DiscardTooShort,

	/// <summary>The hold is over: stop the recording and transcribe it.</summary>
	StopAndTranscribe,
}
