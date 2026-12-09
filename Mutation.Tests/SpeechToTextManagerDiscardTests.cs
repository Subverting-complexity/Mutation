using CognitiveSupport;
using Mutation.Ui;

namespace Mutation.Tests;

/// <summary>
/// Throwing a recording away, for a hold-to-talk press too short to be speech (issue #467).
/// The file goes too, so a run of accidental taps cannot push real recordings out of the
/// session history.
/// </summary>
public class SpeechToTextManagerDiscardTests : IDisposable
{
	private readonly string _tempDirectory = Directory.CreateTempSubdirectory("mutation-discard-").FullName;
	private readonly Settings _settings;

	public SpeechToTextManagerDiscardTests()
	{
		_settings = new Settings
		{
			SpeechToTextSettings = new SpeechToTextSettings { TempDirectory = _tempDirectory },
		};
	}

	public void Dispose()
	{
		try { Directory.Delete(_tempDirectory, recursive: true); } catch { /* best-effort cleanup */ }
	}

	[Fact]
	public async Task Discarding_stops_the_recorder_and_deletes_the_recording()
	{
		var recorder = new StubRecorder();
		using var manager = new SpeechToTextManager(_settings, () => recorder);
		var session = await manager.StartRecordingAsync(0);
		Assert.True(File.Exists(session.FilePath));

		await manager.DiscardRecordingAsync();

		Assert.True(recorder.Stopped);
		Assert.True(recorder.Disposed);
		Assert.False(manager.Recording);
		Assert.Null(manager.CurrentRecordingSession);
		Assert.False(File.Exists(session.FilePath));
	}

	[Fact]
	public async Task Discarding_with_nothing_recording_does_nothing()
	{
		using var manager = new SpeechToTextManager(_settings, () => new StubRecorder());

		await manager.DiscardRecordingAsync();

		Assert.False(manager.Recording);
	}

	private sealed class StubRecorder : IAudioRecorder
	{
		public bool Stopped { get; private set; }
		public bool Disposed { get; private set; }

		public double? TrimmedSpeechSeconds => null;
		public IReadOnlyList<SilenceRemovalPoint> RemovedSilences => Array.Empty<SilenceRemovalPoint>();
		public Exception? CaptureException => null;

		public void StartRecording(int captureDeviceIndex, string outputFile, SilenceTrimmerOptions? silenceOptions = null)
		{
		}

		public void StopRecording() => Stopped = true;

		public void Dispose() => Disposed = true;
	}
}
