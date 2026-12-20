namespace Mutation.Ui.Core;

/// <summary>What a recording is for, decided when it starts (issue #478).</summary>
public enum RecordingPurpose
{
	/// <summary>A dictation: the transcript is formatted and delivered as usual.</summary>
	Dictation,

	/// <summary>
	/// An instruction for the voice settings command. The transcript goes to the command and
	/// is never pasted or put in the transcript box.
	/// </summary>
	VoiceSettingsCommand,
}
