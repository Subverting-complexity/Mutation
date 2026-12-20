using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Ui.Core;

/// <summary>
/// Decides what a Retry on a recording from the history does. Pure, so the rule that a voice
/// settings command recording is never pasted can be asserted without a window or a microphone.
/// </summary>
internal static class RetryTranscriptionPlanner
{
	public const string DictationStartStatus = "Transcribing your recording...";

	public const string DictationFinishedStatus = "Transcript refreshed from the selected session.";

	/// <summary>
	/// A recording made for the voice settings command runs the command again on the new
	/// transcript, the same as the first attempt: model calls, checks and the confirmation
	/// window. Its words are never formatted, pasted or put in the transcript box (issue #486).
	/// Every other recording is retried as a dictation, as before.
	/// </summary>
	public static RetryTranscriptionPlan For(SpeechSession session) =>
		session.Purpose == RecordingPurpose.VoiceSettingsCommand
			? new RetryTranscriptionPlan(
				RecordingPurpose.VoiceSettingsCommand,
				VoiceSettingsMessages.RetryingCommand,
				FinishedStatus: null)
			: new RetryTranscriptionPlan(
				RecordingPurpose.Dictation,
				DictationStartStatus,
				DictationFinishedStatus);
}
