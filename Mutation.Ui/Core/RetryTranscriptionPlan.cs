namespace Mutation.Ui.Core;

/// <summary>
/// What a Retry on a recording from the history does with the new transcript, and what the
/// status line says while it runs.
/// </summary>
/// <param name="Purpose">
/// Where the new transcript goes: delivered as a dictation, or handed to the voice settings
/// command. It is also the purpose the state changes carry, so a voice command Retry leaves the
/// transcript box alone (issue #487).
/// </param>
/// <param name="StartStatus">Said when the Retry starts.</param>
/// <param name="FinishedStatus">
/// Said once the transcript is handed on, or null when the side that takes it says what happens
/// next. The voice settings command shows its own status, and a line from here would replace it.
/// </param>
internal sealed record RetryTranscriptionPlan(
	RecordingPurpose Purpose,
	string StartStatus,
	string? FinishedStatus);
