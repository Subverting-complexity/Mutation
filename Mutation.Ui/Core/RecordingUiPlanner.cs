namespace Mutation.Ui.Core;

/// <summary>
/// Turns a <see cref="RecordingActivity"/> into the window state it calls for. Pure, so
/// the announcement a screen-reader user gets for each activity can be asserted without
/// a window.
/// </summary>
public static class RecordingUiPlanner
{
	public const string RecordingPlaceholder = "Recording...";
	public const string TranscribingPlaceholder = "Transcribing...";
	public const string ProcessingWithLlmPlaceholder = "Processing with LLM...";

	/// <param name="purpose">
	/// What the recording is for. A voice settings command never writes to the transcript box
	/// (issue #487): its transcript goes to the command, so the box keeps the user's last
	/// dictation, edits included, and stays theirs to edit. The button and the status line
	/// still say what is running, so a screen-reader user hears the same progress as before.
	/// </param>
	public static RecordingUiPlan For(RecordingActivity activity, RecordingPurpose purpose = RecordingPurpose.Dictation)
	{
		RecordingUiPlan plan = ForDictation(activity);
		return purpose == RecordingPurpose.VoiceSettingsCommand
			? plan with { TranscriptReadOnly = false, TranscriptText = null }
			: plan;
	}

	private static RecordingUiPlan ForDictation(RecordingActivity activity) => activity switch
	{
		RecordingActivity.Recording => new RecordingUiPlan(
			ButtonLabel: "Stop",
			ButtonDescription: null,
			ButtonEnabled: true,
			TranscriptReadOnly: true,
			TranscriptText: RecordingPlaceholder,
			PlayStartBeep: true),

		RecordingActivity.Transcribing => new RecordingUiPlan(
			ButtonLabel: TranscribingPlaceholder,
			// Not "wait for it to finish": pressing the shortcut again cancels, which is
			// what the guide tells the user and what DictationPressPlanner does. The button
			// is disabled here, so this text is the only place that says so.
			ButtonDescription: "Turning your recording into text. Press the shortcut again to give up on this recording.",
			ButtonEnabled: false,
			TranscriptReadOnly: true,
			TranscriptText: TranscribingPlaceholder,
			PlayStartBeep: false),

		// The one busy state that leaves its button live. The model call is the longest
		// wait in the flow and the only one the user may well want out of, so the button
		// that started it stays enabled and says what pressing it now does — otherwise the
		// cancel exists only on the shortcut (issue #256). The box names the step that is
		// really running rather than leaving "Transcribing..." standing over it.
		RecordingActivity.ProcessingWithLlm => new RecordingUiPlan(
			ButtonLabel: "Stop LLM processing",
			ButtonDescription: "Stop the language model and keep the transcript as it is",
			ButtonEnabled: true,
			TranscriptReadOnly: true,
			TranscriptText: ProcessingWithLlmPlaceholder,
			PlayStartBeep: false),

		// Idle in every respect, except that the placeholder is cleared. Nothing was
		// delivered into the box, so what is in it is the "Transcribing..." this run
		// put there — and a screen reader would read that back as work still running.
		RecordingActivity.Cancelled => new RecordingUiPlan(
			ButtonLabel: "Record",
			ButtonDescription: null,
			ButtonEnabled: true,
			TranscriptReadOnly: false,
			TranscriptText: string.Empty,
			PlayStartBeep: false),

		_ => new RecordingUiPlan(
			ButtonLabel: "Record",
			ButtonDescription: null,
			ButtonEnabled: true,
			TranscriptReadOnly: false,
			TranscriptText: null,
			PlayStartBeep: false),
	};
}
