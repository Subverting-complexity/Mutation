using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CognitiveSupport;
using Mutation.Ui;
using Mutation.Ui.Core;
using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

// Covers issue #486: a recording made for the voice settings command stays in the history, and
// Retry on it used to deliver the spoken instruction as a dictation, pasting it. Retry now runs
// the voice settings command again on the new transcript. The purpose is kept in the recording's
// file name, so it is still known after a restart, when the history is read back from disk.
public class RetryVoiceCommandRecordingTests : IDisposable
{
	private readonly string _tempDirectory;
	private readonly Settings _settings;

	public RetryVoiceCommandRecordingTests()
	{
		_tempDirectory = Path.Combine(Path.GetTempPath(), "MutationTests_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_tempDirectory);
		_settings = new Settings
		{
			SpeechToTextSettings = new SpeechToTextSettings
			{
				TempDirectory = _tempDirectory
			}
		};
	}

	public void Dispose()
	{
		try
		{
			Directory.Delete(_tempDirectory, recursive: true);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	[Fact]
	public void Retry_on_a_voice_command_recording_runs_the_command_and_never_delivers_a_dictation()
	{
		var session = new SpeechSession(
			@"C:\sessions\session_2026-01-01_10-00-00_voice-command.ogg",
			new DateTime(2026, 1, 1, 10, 0, 0),
			RecordingPurpose.VoiceSettingsCommand);

		RetryTranscriptionPlan plan = RetryTranscriptionPlanner.For(session);

		Assert.Equal(RecordingPurpose.VoiceSettingsCommand, plan.Purpose);
		Assert.Equal(VoiceSettingsMessages.RetryingCommand, plan.StartStatus);
		// The command shows its own status next; a line from Retry would replace it.
		Assert.Null(plan.FinishedStatus);
	}

	[Fact]
	public void Retry_on_a_voice_command_recording_leaves_the_transcript_box_alone()
	{
		var session = new SpeechSession(
			@"C:\sessions\session_2026-01-01_10-00-00_voice-command.ogg",
			new DateTime(2026, 1, 1, 10, 0, 0),
			RecordingPurpose.VoiceSettingsCommand);

		RetryTranscriptionPlan plan = RetryTranscriptionPlanner.For(session);

		// Every state a Retry raises carries the plan's purpose, so none of them writes a
		// placeholder into the box or clears it.
		foreach (var activity in new[] { RecordingActivity.Transcribing, RecordingActivity.Cancelled, RecordingActivity.Idle })
			Assert.Null(RecordingUiPlanner.For(activity, plan.Purpose).TranscriptText);
	}

	[Fact]
	public void Retry_on_a_dictation_recording_is_unchanged()
	{
		var session = new SpeechSession(@"C:\sessions\session_2026-01-01_10-00-00.ogg", new DateTime(2026, 1, 1, 10, 0, 0));

		RetryTranscriptionPlan plan = RetryTranscriptionPlanner.For(session);

		Assert.Equal(RecordingPurpose.Dictation, plan.Purpose);
		Assert.Equal("Transcribing your recording...", plan.StartStatus);
		Assert.Equal("Transcript refreshed from the selected session.", plan.FinishedStatus);
	}

	[Fact]
	public async Task A_voice_command_recording_is_still_a_voice_command_after_a_restart()
	{
		SpeechSession recorded;
		using (var manager = new SpeechToTextManager(_settings, () => new SilentRecorder()))
		{
			recorded = await manager.StartRecordingAsync(0, purpose: RecordingPurpose.VoiceSettingsCommand);
		}

		Assert.Equal(RecordingPurpose.VoiceSettingsCommand, recorded.Purpose);
		Assert.Contains(SpeechToTextManager.VoiceCommandMarker, recorded.FileName, StringComparison.Ordinal);

		// A new manager reads the history back from disk, as the app does when it starts.
		using var restarted = new SpeechToTextManager(_settings, () => new SilentRecorder());
		SpeechSession reloaded = Assert.Single(restarted.GetSessions());

		Assert.Equal(recorded.FilePath, reloaded.FilePath);
		Assert.Equal(recorded.Timestamp, reloaded.Timestamp);
		Assert.Equal(RecordingPurpose.VoiceSettingsCommand, reloaded.Purpose);
		Assert.Equal(RecordingPurpose.VoiceSettingsCommand, RetryTranscriptionPlanner.For(reloaded).Purpose);
	}

	[Fact]
	public async Task A_dictation_recording_has_no_marker_and_reads_back_as_a_dictation()
	{
		SpeechSession recorded;
		using (var manager = new SpeechToTextManager(_settings, () => new SilentRecorder()))
		{
			recorded = await manager.StartRecordingAsync(0);
		}

		Assert.Equal(RecordingPurpose.Dictation, recorded.Purpose);
		Assert.DoesNotContain(SpeechToTextManager.VoiceCommandMarker, recorded.FileName, StringComparison.OrdinalIgnoreCase);

		using var restarted = new SpeechToTextManager(_settings, () => new SilentRecorder());
		SpeechSession reloaded = Assert.Single(restarted.GetSessions());

		Assert.Equal(RecordingPurpose.Dictation, reloaded.Purpose);
	}

	// Recordings from before the marker existed, and files whose names only look similar.
	[Theory]
	[InlineData("session_2026-01-01_10-00-00.ogg", true, RecordingPurpose.Dictation)]
	[InlineData("session_2026-01-01_10-00-00.mp3", true, RecordingPurpose.Dictation)]
	[InlineData("session_2026-01-01_10-00-00_voice-command.ogg", true, RecordingPurpose.VoiceSettingsCommand)]
	[InlineData("session_2026-01-01_10-00-00_something-else.ogg", false, RecordingPurpose.Dictation)]
	[InlineData("session_2026-01-01_10-00-00.ogg_voice-command", false, RecordingPurpose.Dictation)]
	public void The_history_reads_the_purpose_from_the_file_name(string fileName, bool listed, RecordingPurpose expected)
	{
		string sessions = Path.Combine(_tempDirectory, Constants.SessionsDirectoryName);
		Directory.CreateDirectory(sessions);
		File.WriteAllText(Path.Combine(sessions, fileName), "audio");

		using var manager = new SpeechToTextManager(_settings, () => new SilentRecorder());
		IReadOnlyList<SpeechSession> history = manager.GetSessions();

		if (!listed)
		{
			Assert.Empty(history);
			return;
		}

		Assert.Equal(expected, Assert.Single(history).Purpose);
	}

	private sealed class SilentRecorder : IAudioRecorder
	{
		public double? TrimmedSpeechSeconds => null;
		public IReadOnlyList<SilenceRemovalPoint> RemovedSilences => Array.Empty<SilenceRemovalPoint>();
		public Exception? CaptureException => null;

		public void StartRecording(int captureDeviceIndex, string outputFile, SilenceTrimmerOptions? silenceOptions = null)
		{
		}

		public void StopRecording()
		{
		}

		public void Dispose()
		{
		}
	}
}
