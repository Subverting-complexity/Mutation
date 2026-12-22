using CognitiveSupport;
using Mutation.Ui.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Mutation.Ui;

public class SpeechToTextManager : IDisposable
{
	private const string SessionFilePrefix = "session_";
	private const string SessionTimestampFormat = "yyyy-MM-dd_HH-mm-ss";

	/// <summary>
	/// Added to the name of a recording made for the voice settings command. The purpose has
	/// to outlive the app, because the recording stays in the history after a restart, and a
	/// Retry that cannot tell it was a command would paste the instruction as a dictation
	/// (issue #486). In the name rather than in a file beside it, so it is created, kept and
	/// deleted with the recording and can never be left behind or point at the wrong one.
	/// </summary>
	internal const string VoiceCommandMarker = "_voice-command";

	private static readonly TimeSpan SessionRetryDelay = TimeSpan.FromSeconds(1);
	private static readonly Regex SessionFilePattern = new(
			  "^session_(\\d{4}-\\d{2}-\\d{2}_\\d{2}-\\d{2}-\\d{2})(" + VoiceCommandMarker + ")?\\.[A-Za-z0-9]+$",
			  RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

	private readonly Settings _settings;
	private readonly SpeechToTextState _state;
	private readonly Func<IAudioRecorder> _recorderFactory;
	private readonly ChunkedTranscriber _transcriber;
	private readonly SilenceRemovalLog _silenceRemovalLog = new();
	private IAudioRecorder? _audioRecorder;
	private readonly object _sessionLock = new();
	private SpeechSession? _currentRecordingSession;

	public SpeechToTextManager(Settings settings)
		: this(settings, () => new CognitiveSupport.AudioRecorder(settings.AudioSettings?.RecordingBoostDb ?? 0))
	{
	}

	// Test seam: injects the recorder so a start can be made to fail on demand
	// without real NAudio hardware.
	internal SpeechToTextManager(Settings settings, Func<IAudioRecorder> recorderFactory)
		: this(settings, recorderFactory, new ChunkedTranscriber())
	{
	}

	// Test seam: injects the transcriber so the split-and-upload path can be driven
	// without a codec or a network.
	internal SpeechToTextManager(Settings settings, Func<IAudioRecorder> recorderFactory, ChunkedTranscriber transcriber)
	{
		_settings = settings ?? throw new ArgumentNullException(nameof(settings));
		_recorderFactory = recorderFactory ?? throw new ArgumentNullException(nameof(recorderFactory));
		_transcriber = transcriber ?? throw new ArgumentNullException(nameof(transcriber));
		_state = new SpeechToTextState(() => _audioRecorder);
	}

	public bool Recording => _state.RecordingAudio;
	public bool Transcribing => _state.TranscribingAudio;
	/// <summary>Whether a cancel has been asked for and the transcription is winding down.</summary>
	public bool TranscriptionCancelRequested => _state.CancellationRequested;

	public SpeechSession? CurrentRecordingSession
	{
		get
		{
			lock (_sessionLock)
			{
				return _currentRecordingSession;
			}
		}
	}

	// The setting may name variables such as %USERPROFILE%, so it is expanded on each use
	// rather than handed to Path.Combine as typed.
	private string TempDirectory => FolderPathVariables.Expand(_settings.SpeechToTextSettings!.TempDirectory);

	private string SessionsDirectory => Path.Combine(TempDirectory, Constants.SessionsDirectoryName);

	// Minimum trimmed speech below which we treat a recording as "no speech detected".
	private const double MinSpeechSecondsForTranscription = 0.25;

	private SilenceTrimmerOptions? BuildSilenceOptions()
	{
		var stt = _settings.SpeechToTextSettings;
		if (stt is null || !stt.EnableSilenceStripping)
			return null;

		return new SilenceTrimmerOptions(
			stt.SilenceThresholdDbFs,
			stt.MinSilenceSeconds,
			stt.SilenceGuardMilliseconds);
	}

	// Read at transcription time (and clamped defensively) so a changed setting takes
	// effect without an app restart, and a hand-edited out-of-range value cannot ask for
	// a chunk size the service would reject.
	private long MaxUploadBytes => SpeechToTextSettings.ClampTranscriptionUploadBytes(
		_settings.SpeechToTextSettings?.MaxTranscriptionUploadBytes
		?? SpeechToTextSettings.DefaultMaxTranscriptionUploadBytes);

	private string ChunkWorkingDirectory => _settings.SpeechToTextSettings?.TempDirectory is null
		? Path.GetTempPath()
		: TempDirectory;

	/// <summary>
	/// Sends a processed recording for transcription, splitting it first if it is over the
	/// configured upload limit. Cuts prefer the pauses the trimmer removed from this very
	/// file, so a chunk boundary lands between sentences rather than mid-word.
	/// </summary>
	private Task<string> TranscribeAsync(ISpeechToTextService service, string prompt, string audioFilePath, int timeoutSeconds, CancellationToken token) =>
		_transcriber.TranscribeAsync(
			service,
			prompt,
			audioFilePath,
			_silenceRemovalLog.PointsFor(audioFilePath),
			MaxUploadBytes,
			ChunkWorkingDirectory,
			timeoutSeconds,
			token);

	public bool HasRecordedAudio()
	{
		foreach (var session in GetSessions())
		{
			if (TryGetFileLength(session.FilePath, out var length) && length > 0)
				return true;
		}

		return false;
	}

	public bool TryGetLatestRecording(out string path)
	{
		foreach (var session in GetSessions())
		{
			if (TryGetFileLength(session.FilePath, out var length) && length > 0)
			{
				path = session.FilePath;
				return true;
			}
		}

		path = string.Empty;
		return false;
	}

	public IReadOnlyList<SpeechSession> GetSessions()
	{
		lock (_sessionLock)
		{
			try
			{
				if (!Directory.Exists(SessionsDirectory))
					return Array.Empty<SpeechSession>();

				var sessions = new List<SpeechSession>();
				foreach (var file in Directory.EnumerateFiles(SessionsDirectory))
				{
					if (TryCreateSession(file, out var session))
						sessions.Add(session);
				}

				sessions.Sort((left, right) => right.Timestamp.CompareTo(left.Timestamp));

				if (_currentRecordingSession != null && !sessions.Any(s => PathEquality.SamePath(s.FilePath, _currentRecordingSession.FilePath)))
					sessions.Insert(0, _currentRecordingSession);

				return sessions.ToArray();
			}
			catch (DirectoryNotFoundException)
			{
				return Array.Empty<SpeechSession>();
			}
			catch (UnauthorizedAccessException)
			{
				return Array.Empty<SpeechSession>();
			}
			catch (PathTooLongException)
			{
				return Array.Empty<SpeechSession>();
			}
			catch (IOException)
			{
				return Array.Empty<SpeechSession>();
			}

		}
	}

	/// <summary>
	/// Bounded wait for the recorder lock when starting a recording. A previous
	/// transcription can hold the lock across its whole network call, so an
	/// unbounded wait would leave the app claiming to listen while capturing
	/// nothing. Tests inject a shorter value via <see cref="StartRecordingAsync(int, TimeSpan?, RecordingPurpose)"/>.
	/// </summary>
	private static readonly TimeSpan DefaultStartRecordingLockTimeout = TimeSpan.FromSeconds(5);

	/// <param name="purpose">
	/// What the recording is for. Kept in its file name, so it is still known when the
	/// recording is picked from the history after a restart (issue #486).
	/// </param>
	public async Task<SpeechSession> StartRecordingAsync(int microphoneDeviceIndex, TimeSpan? lockTimeout = null, RecordingPurpose purpose = RecordingPurpose.Dictation)
	{
		bool acquired = await _state.AudioRecorderLock
			.WaitAsync(lockTimeout ?? DefaultStartRecordingLockTimeout)
			.ConfigureAwait(false);
		if (!acquired)
			throw new RecorderBusyException("The previous operation is still finishing; recording could not start.");

		try
		{
			// Reject a second start while a recorder is already live. Overwriting
			// the field would orphan the running capture — its mic is never
			// released and its .ogg never finalized. Guard before creating the
			// session file so a rejected entry leaves nothing behind.
			if (_audioRecorder != null)
				throw new InvalidOperationException("A recording is already in progress.");

			// Create the session file only after winning the lock so a busy
			// timeout leaves no orphaned empty session in the history.
			EnsureSessionsDirectory();
			string path = await CreateSessionFileAsync(".ogg", purpose).ConfigureAwait(false);
			if (!TryCreateSession(path, out var session))
				throw new InvalidOperationException($"Generated session path '{Path.GetFileName(path)}' could not be parsed.");

			lock (_sessionLock)
			{
				_currentRecordingSession = session;
			}

			// Start into a local first; commit the field only once StartRecording
			// succeeds. A failed start (device unplugged, NAudio error) must not
			// leave the manager reporting "recording" with no active capture.
			IAudioRecorder recorder = _recorderFactory();
			try
			{
				recorder.StartRecording(microphoneDeviceIndex, path, BuildSilenceOptions());
			}
			catch
			{
				recorder.Dispose();
				lock (_sessionLock)
				{
					_currentRecordingSession = null;
				}
				TryDeleteSessionFile(path);
				throw;
			}

			_audioRecorder = recorder;
			return session;
		}
		finally
		{
			_state.AudioRecorderLock.Release();
		}
	}

	/// <param name="onRecordingStopped">
	/// Raised once the recorder has been stopped and disposed, before anything that can
	/// throw and before the transcription request. That is the only point at which
	/// "capture has ended" is true and the microphone is closed, so a caller can signal
	/// it audibly without the sound bleeding into the recording it is ending.
	/// Required rather than optional: issue #268 was caused by the end-of-recording
	/// signal quietly losing its only caller, so every stop path has to state what it
	/// does about it and the compiler has to notice when one stops.
	/// </param>
	public async Task<string> StopRecordingAndTranscribeAsync(ISpeechToTextService service, string prompt, CancellationToken token, Action onRecordingStopped)
	{
		if (service is null)
			throw new ArgumentNullException(nameof(service));

		SpeechSession? recordingSession;
		lock (_sessionLock)
		{
			recordingSession = _currentRecordingSession;
		}

		if (recordingSession is null)
			throw new InvalidOperationException("No recording is currently in progress.");

		await _state.AudioRecorderLock.WaitAsync(token).ConfigureAwait(false);
		try
		{
			var transcribeToken = _state.StartTranscription(token);
			try
			{
				// Stopping blocks: it resets the capture device and then waits for the
				// driver to hand over the buffers it has already filled, and disposing
				// flushes the encoder to disk. Run off the calling thread so a slow or
				// wedged audio driver cannot freeze the window — and the screen reader
				// with it — while the user waits to hear the end-of-recording beep.
				(double? trimmedSpeechSeconds, Exception? captureError, IReadOnlyList<SilenceRemovalPoint> removedSilences) = await Task.Run(() =>
				{
					IAudioRecorder? recorder = _audioRecorder;
					_audioRecorder = null;
					recorder?.StopRecording();
					var trimmed = recorder?.TrimmedSpeechSeconds;
					var error = recorder?.CaptureException;
					var removed = recorder?.RemovedSilences ?? Array.Empty<SilenceRemovalPoint>();
					recorder?.Dispose();
					return (trimmed, error, removed);
				});

				// Recorded before the checks below so the points are available to the
				// chunker no matter which way this call goes on from here.
				_silenceRemovalLog.Record(recordingSession.FilePath, removedSilences);

				// Before the cancellation and capture-error checks below: capture has
				// ended however this call turns out, so the end-of-recording signal is
				// owed to the user even when there is nothing left to transcribe.
				NotifyRecordingStopped(onRecordingStopped);

				transcribeToken.ThrowIfCancellationRequested();

				// A failure on the capture thread was deferred to here so it surfaces as a
				// normal error (handled by AudioSessionManager) instead of crashing.
				if (captureError is not null)
					throw new InvalidOperationException("Audio capture failed during recording.", captureError);

				// When silence stripping ran and left almost no speech, skip the API call.
				if (trimmedSpeechSeconds is double seconds && seconds < MinSpeechSecondsForTranscription)
					throw new NoSpeechDetectedException("No speech detected after trimming silence.");

				int liveTimeout = _settings.SpeechToTextSettings?.LiveTranscriptionTimeoutSeconds ?? 60;
				return await TranscribeAsync(service, prompt, recordingSession.FilePath, liveTimeout, transcribeToken).ConfigureAwait(false);
			}
			finally
			{
				_state.EndTranscription();
			}
		}
		finally
		{
			lock (_sessionLock)
			{
				_currentRecordingSession = null;
			}

			_state.AudioRecorderLock.Release();
		}
	}

	// A notification is a courtesy to the caller, never a reason to fail the
	// transcription the user is actually waiting on. A null handed in past the
	// non-nullable parameter is caught here too, for the same reason.
	private static void NotifyRecordingStopped(Action onRecordingStopped)
	{
		try
		{
			onRecordingStopped();
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("End-of-recording notification", ex);
		}
	}

	public async Task<string> TranscribeExistingRecordingAsync(ISpeechToTextService service, SpeechSession session, string prompt, CancellationToken token)
	{
		if (service is null)
			throw new ArgumentNullException(nameof(service));
		if (session is null)
			throw new ArgumentNullException(nameof(session));

		await _state.AudioRecorderLock.WaitAsync(token).ConfigureAwait(false);
		try
		{
			if (_audioRecorder != null)
				throw new InvalidOperationException("Recording is currently in progress.");

			if (!File.Exists(session.FilePath))
				throw new FileNotFoundException("Selected session file is missing.", session.FilePath);

			string text = string.Empty;
			var transcribeToken = _state.StartTranscription(token);
			try
			{
				int timeout = _settings.SpeechToTextSettings?.FileTranscriptionTimeoutSeconds ?? 300;
				text = await TranscribeAsync(service, prompt, session.FilePath, timeout, transcribeToken).ConfigureAwait(false);
			}
			finally
			{
				_state.EndTranscription();
			}

			return text;
		}
		finally
		{
			_state.AudioRecorderLock.Release();
		}
	}

	public void CancelTranscription()
	{
		_state.CancelTranscription();
	}

	public async Task StopRecordingAsync()
	{
		await _state.AudioRecorderLock.WaitAsync().ConfigureAwait(false);
		try
		{
			_audioRecorder?.StopRecording();
			_audioRecorder?.Dispose();
			_audioRecorder = null;
		}
		finally
		{
			lock (_sessionLock)
			{
				_currentRecordingSession = null;
			}

			_state.AudioRecorderLock.Release();
		}
	}

	/// <summary>
	/// Stops the live recording without transcribing it, and deletes its file. Used when a
	/// hold-to-talk press was too short to be speech (issue #467). A no-op when nothing is
	/// recording.
	/// </summary>
	public async Task DiscardRecordingAsync()
	{
		await _state.AudioRecorderLock.WaitAsync().ConfigureAwait(false);
		string? discardedPath = null;
		try
		{
			IAudioRecorder? recorder = _audioRecorder;
			_audioRecorder = null;
			if (recorder is not null)
			{
				lock (_sessionLock)
				{
					discardedPath = _currentRecordingSession?.FilePath;
				}

				// Off the calling thread for the same reason as the transcribing stop: closing
				// the device waits on the driver, and a slow one must not freeze the window.
				await Task.Run(() =>
				{
					try
					{
						recorder.StopRecording();
					}
					finally
					{
						recorder.Dispose();
					}
				}).ConfigureAwait(false);
			}
		}
		finally
		{
			lock (_sessionLock)
			{
				_currentRecordingSession = null;
			}

			_state.AudioRecorderLock.Release();
		}

		if (discardedPath is not null)
			TryDeleteSessionFile(discardedPath);
	}

	public async Task<SpeechSession> ImportUploadedAudioAsync(string sourcePath, CancellationToken token)
	{
		if (string.IsNullOrWhiteSpace(sourcePath))
			throw new ArgumentException("Source path is required.", nameof(sourcePath));

		EnsureSessionsDirectory();

		string extension = Path.GetExtension(sourcePath);
		if (string.IsNullOrWhiteSpace(extension))
			throw new InvalidOperationException("Uploaded audio must have a file extension.");

		var silenceOptions = BuildSilenceOptions();

		// Video files always need decoding; audio files are decoded too when silence
		// stripping is enabled so their silent gaps get trimmed (otherwise copied as-is).
		if (AudioFileConverter.IsVideoFile(sourcePath) || silenceOptions is not null)
		{
			string destinationPath = await CreateSessionFileAsync(".ogg").ConfigureAwait(false);
			// The token goes into the conversion itself, not just Task.Run: a long video
			// takes minutes to decode, and cancelling only the scheduling would leave the
			// user watching a job they already gave up on.
			var removedSilences = await Task.Run(() => AudioFileConverter.ConvertToOgg(sourcePath, destinationPath, silenceOptions, token), token).ConfigureAwait(false);

			// The caller transcribes this session next, so the pauses just stripped out of
			// it are still the right ones to cut at if it turns out to be too big to send.
			_silenceRemovalLog.Record(destinationPath, removedSilences);

			if (!TryCreateSession(destinationPath, out var convertedSession))
				throw new InvalidOperationException($"Unable to parse converted session '{Path.GetFileName(destinationPath)}'.");

			return convertedSession;
		}

		// For audio files, copy directly
		string audioDestinationPath = await CreateSessionFileAsync(extension).ConfigureAwait(false);
		await CopyFileAsync(sourcePath, audioDestinationPath, token).ConfigureAwait(false);

		if (!TryCreateSession(audioDestinationPath, out var session))
			throw new InvalidOperationException($"Unable to parse uploaded session '{Path.GetFileName(audioDestinationPath)}'.");

		return session;
	}

	public async Task<SpeechSession> DuplicateSessionAsync(SpeechSession sourceSession, CancellationToken token)
	{
		if (sourceSession is null)
			throw new ArgumentNullException(nameof(sourceSession));

		await Task.Delay(SessionRetryDelay, token).ConfigureAwait(false);

		string destinationPath = await CreateSessionFileAsync(sourceSession.Extension, sourceSession.Purpose).ConfigureAwait(false);
		await CopyFileAsync(sourceSession.FilePath, destinationPath, token).ConfigureAwait(false);

		if (!TryCreateSession(destinationPath, out var session))
			throw new InvalidOperationException($"Unable to parse duplicated session '{Path.GetFileName(destinationPath)}'.");

		return session;
	}

	public Task CleanupSessionsAsync(IEnumerable<string> exclusionPaths)
	{
		if (exclusionPaths is null)
			exclusionPaths = Array.Empty<string>();

		// Normalized, because a miss here deletes a recording that was meant to be kept — the
		// one selected, the one playing, or the one still being recorded. This used to be a
		// plain case-insensitive compare, so a path spelled differently from the one the
		// session scan produced would not have matched (issue #306).
		var exclusions = new List<string>(exclusionPaths.Where(p => !string.IsNullOrWhiteSpace(p)));

		lock (_sessionLock)
		{
			if (_currentRecordingSession != null)
				exclusions.Add(_currentRecordingSession.FilePath);
		}

		return Task.Run(() => CleanupSessionsInternal(exclusions));
	}

	private void CleanupSessionsInternal(IReadOnlyCollection<string> exclusions)
	{
		try
		{
			if (!Directory.Exists(SessionsDirectory))
				return;

			var sessions = new List<SpeechSession>();
			foreach (var file in Directory.EnumerateFiles(SessionsDirectory))
			{
				if (TryCreateSession(file, out var session))
					sessions.Add(session);
			}

			// Read the retention cap at cleanup time (clamped defensively) so a changed
			// setting takes effect without an app restart, and a hand-edited out-of-range
			// JSON value cannot break cleanup.
			int maxRetained = SpeechToTextSettings.ClampRetainedSessions(
				_settings.SpeechToTextSettings?.MaxRetainedSessions
				?? SpeechToTextSettings.DefaultMaxRetainedSessions);

			foreach (var session in SessionRetentionPlanner.SelectSessionsToDelete(sessions, exclusions, maxRetained))
			{
				try
				{
					File.Delete(session.FilePath);
				}
				catch (DirectoryNotFoundException)
				{
					continue;
				}
				catch (UnauthorizedAccessException)
				{
					continue;
				}
				catch (PathTooLongException)
				{
					continue;
				}
				catch (IOException)
				{
					continue;
				}
			}
		}
		catch (DirectoryNotFoundException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
		catch (PathTooLongException)
		{
		}
		catch (IOException)
		{
			// Best-effort cleanup.
		}
	}

	private void EnsureSessionsDirectory()
	{
		Directory.CreateDirectory(SessionsDirectory);
	}

	private async Task<string> CreateSessionFileAsync(string extension, RecordingPurpose purpose = RecordingPurpose.Dictation)
	{
		if (string.IsNullOrWhiteSpace(extension))
			throw new ArgumentException("Extension cannot be empty.", nameof(extension));

		extension = NormalizeExtension(extension);
		string marker = purpose == RecordingPurpose.VoiceSettingsCommand ? VoiceCommandMarker : string.Empty;

		for (int attempt = 0; attempt < 3; attempt++)
		{
			string timestamp = DateTime.Now.ToString(SessionTimestampFormat, CultureInfo.InvariantCulture);
			string fileName = $"{SessionFilePrefix}{timestamp}{marker}{extension}";
			string path = Path.Combine(SessionsDirectory, fileName);

			try
			{
				using (new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
				{
				}
				return path;
			}
			catch (UnauthorizedAccessException)
			{
				throw;
			}
			catch (DirectoryNotFoundException)
			{
				throw;
			}
			catch (PathTooLongException)
			{
				throw;
			}
			catch (IOException)
			{
				if (attempt == 2)
					throw;

				await Task.Delay(SessionRetryDelay).ConfigureAwait(false);
			}

		}

		throw new IOException("Failed to create a unique session file name.");
	}

	// Best-effort removal of a just-created session file whose recording never
	// started, so a failed start leaves no empty session lingering in history.
	private static void TryDeleteSessionFile(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (DirectoryNotFoundException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
		catch (PathTooLongException)
		{
		}
		catch (IOException)
		{
		}
	}

	private static async Task CopyFileAsync(string sourcePath, string destinationPath, CancellationToken token)
	{
		await using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
		await using var destination = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None);
		await source.CopyToAsync(destination, 81920, token).ConfigureAwait(false);
	}

	private static bool TryCreateSession(string filePath, out SpeechSession session)
	{
		session = null!;
		string fileName = Path.GetFileName(filePath);
		var match = SessionFilePattern.Match(fileName);
		if (!match.Success)
			return false;

		string timestampText = match.Groups[1].Value;
		if (!DateTime.TryParseExact(timestampText, SessionTimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timestamp))
			return false;

		// Only a name that carries the marker is a voice command. Every other recording,
		// including one made before the marker existed, is a dictation.
		RecordingPurpose purpose = match.Groups[2].Success
			? RecordingPurpose.VoiceSettingsCommand
			: RecordingPurpose.Dictation;

		session = new SpeechSession(filePath, timestamp, purpose);
		return true;
	}

	private static string NormalizeExtension(string extension)
	{
		return extension.StartsWith(".", StringComparison.Ordinal) ? extension : $".{extension}";
	}

	private static bool TryGetFileLength(string path, out long length)
	{
		length = 0;
		try
		{
			var info = new FileInfo(path);
			if (!info.Exists)
				return false;

			length = info.Length;
			return true;
		}
		catch (UnauthorizedAccessException)
		{
			return false;
		}
		catch (DirectoryNotFoundException)
		{
			return false;
		}
		catch (PathTooLongException)
		{
			return false;
		}
		catch (IOException)
		{
			return false;
		}
	}

	public void Dispose()
	{
		_state.Dispose();
		_audioRecorder?.Dispose();
	}
}
