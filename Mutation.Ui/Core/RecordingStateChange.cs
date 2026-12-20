namespace Mutation.Ui.Core;

/// <summary>
/// A change in what the audio session is doing, with what the recording is for.
/// </summary>
/// <remarks>
/// The purpose travels with the activity for the same reason the activity travels with the
/// event: the handler runs later, on the UI thread, so it cannot read either back off the
/// session. Without the purpose, a voice settings command recording looked like a dictation
/// and put "Recording..." and "Transcribing..." into the transcript box, then cleared it,
/// throwing away the user's last dictation (issue #487).
/// </remarks>
/// <param name="Activity">The activity the session is entering.</param>
/// <param name="Purpose">What the recording behind this activity is for.</param>
public readonly record struct RecordingStateChange(
	RecordingActivity Activity,
	RecordingPurpose Purpose = RecordingPurpose.Dictation);
