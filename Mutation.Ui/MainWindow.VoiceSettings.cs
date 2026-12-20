using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CognitiveSupport;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Mutation.Ui.Core;
using Mutation.Ui.Core.VoiceSettings;
using Mutation.Ui.Services;
using Mutation.Ui.Views;
using Windows.System;
using Windows.UI.Core;
using WinRT.Interop;

namespace Mutation.Ui;

// The voice settings command (issue #478). While the main window has focus, the user holds
// Alt+A (or the shortcut set on the Hotkeys page), says what to change and lets go. The
// recording is transcribed, an AI model works out the changes, and the confirmation window
// shows them. Nothing changes until the user accepts, and the transcript is never pasted.
//
// The hold rules are the ones hold-to-talk dictation uses (HoldToTalkController and its
// tracker), with their own host so the recording is marked as a voice command when it starts.
// The engine (#476) and the window (#477) do the checking and applying; this part wires them
// to the window, the menu and the status line.
public sealed partial class MainWindow
{
	private HoldToTalkController? _voiceSettingsHold;
	private DispatcherQueuePollTimer? _voiceSettingsHoldTimer;
	private VoiceSettingsChangeReviewer? _voiceSettingsReviewer;
	private SettingsBackupStore? _voiceSettingsBackups;
	private VoiceSettingsApplier? _voiceSettingsApplier;
	private ILiveSettingChoices? _voiceSettingsLiveChoices;

	// True from the transcript arriving until the confirmation window has closed. UI thread only.
	private bool _voiceSettingsCommandRunning;

	private HoldToTalkController VoiceSettingsHold
	{
		get
		{
			if (_voiceSettingsHold is null)
			{
				_voiceSettingsHoldTimer = new DispatcherQueuePollTimer(DispatcherQueue);
				_voiceSettingsHold = new HoldToTalkController(
					new HoldToTalkTracker(TimeProvider.System, new Win32KeyStateProbe()),
					_voiceSettingsHoldTimer,
					new VoiceSettingsHoldHost(this),
					// The same release delay and minimum hold as the other hold shortcuts.
					() => HoldToTalkTimings.From(_settings.SpeechToTextSettings));
			}

			return _voiceSettingsHold;
		}
	}

	private ILiveSettingChoices VoiceSettingsLiveChoices => _voiceSettingsLiveChoices ??= new MainWindowLiveChoices(this);

	private VoiceSettingsChangeReviewer VoiceSettingsReviewer =>
		_voiceSettingsReviewer ??= new VoiceSettingsChangeReviewer(VoiceSettingsLiveChoices);

	private SettingsBackupStore VoiceSettingsBackups =>
		_voiceSettingsBackups ??= new SettingsBackupStore(_settingsManager.SettingsFilePath, TimeProvider.System);

	// The live-apply step is the one the Settings dialog runs after a save, so an accepted
	// change takes effect at once (issue #475).
	private VoiceSettingsApplier VoiceSettingsApplier =>
		_voiceSettingsApplier ??= new VoiceSettingsApplier(_settings, _settingsManager, VoiceSettingsReviewer, VoiceSettingsBackups, ApplyLiveSettings);

	/// <summary>
	/// Listens for the voice settings shortcut on the main window's own content. A key press
	/// reaches this only while focus is in the main window: not in another app, and not in the
	/// prompt editor or the confirmation window, which are separate windows. The Settings
	/// dialog and the other dialogs are checked for in <see cref="PressVoiceSettingsCommandAsync"/>.
	/// </summary>
	private void RootContent_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
	{
		if (e.Handled)
			return;

		string? shortcutText = _settings.SpeechToTextSettings?.VoiceSettingsCommandHotKey;
		if (string.IsNullOrWhiteSpace(shortcutText) || !Hotkey.TryParse(shortcutText, out Hotkey? shortcut))
			return;

		if (!MainWindowShortcutMatch.Matches(shortcut, e.Key,
			control: IsDown(VirtualKey.Control),
			shift: IsDown(VirtualKey.Shift),
			alt: IsDown(VirtualKey.Menu),
			win: IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows)))
		{
			return;
		}

		// Handled, so the key does not also reach a focused control or an access key.
		e.Handled = true;

		// Holding the keys repeats the press. The hold tracker polls the keys itself, so a
		// repeat carries nothing new, and answering one would announce "busy" while the user
		// is still speaking.
		if (e.KeyStatus.WasKeyDown)
			return;

		_ = PressVoiceSettingsCommandAsync(shortcut);
	}

	private static bool IsDown(VirtualKey key) =>
		(InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;

	private async Task PressVoiceSettingsCommandAsync(Hotkey shortcut)
	{
		try
		{
			// A dialog on the main window, such as Settings, has its own keys. The shortcut is
			// for the main window itself.
			if (_dialogQueue.IsBusy || _isClosing)
				return;

			if (_voiceSettingsCommandRunning)
			{
				ReportVoiceSettingsFailure(VoiceSettingsMessages.Busy);
				return;
			}

			if (!HoldChord.TryFrom(shortcut, out HoldChord? chord, out string? reason))
			{
				ReportVoiceSettingsFailure(reason);
				return;
			}

			await VoiceSettingsHold.PressAsync(chord, useLlmProcessing: false);
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("Voice settings command", ex);
			ReportVoiceSettingsFailure(ex.Message);
		}
	}

	private void AudioSessionManager_VoiceCommandTranscriptReady(object? sender, string transcript)
	{
		DispatcherQueue.TryEnqueue(async () => await RunVoiceSettingsCommandAsync(transcript));
	}

	private async Task RunVoiceSettingsCommandAsync(string transcript)
	{
		if (_isClosing)
			return;

		// The shortcut refuses a second command while one runs, but Retry on a voice command
		// recording can still hand one over (issue #486). Said rather than dropped, so the
		// user is not left waiting on a command that never started.
		if (_voiceSettingsCommandRunning)
		{
			ReportVoiceSettingsFailure(VoiceSettingsMessages.Busy);
			return;
		}

		_voiceSettingsCommandRunning = true;
		try
		{
			ShowStatus(VoiceSettingsMessages.StatusTitle, VoiceSettingsMessages.WorkingOut, InfoBarSeverity.Informational);

			var command = new VoiceSettingsCommand(_llmService, VoiceSettingsReviewer, VoiceSettingsLiveChoices);
			var result = await command.WorkOutAsync(transcript, _settings, _shutdownCts.Token);
			if (_isClosing)
				return;

			if (result.Confirmation is null)
			{
				ReportVoiceSettingsFailure(result.Failure ?? VoiceSettingsMessages.ReplyNotJson);
				return;
			}

			// The Settings dialog may have been opened while the model was working. It holds its
			// own copy of every setting and saves the whole copy when it closes, so a change
			// accepted now would be overwritten by that save, after the user was told it was made.
			if (_dialogQueue.IsBusy)
			{
				ReportVoiceSettingsFailure(VoiceSettingsMessages.DialogOpen);
				return;
			}

			var acceptance = new VoiceChangeAcceptance(_settings, VoiceSettingsReviewer, VoiceSettingsApplier);
			VoiceConfirmationResult closed = await VoiceSettingsConfirmationWindow.ShowAsync(
				result.Confirmation,
				acceptance.Accept,
				WindowNative.GetWindowHandle(this));

			if (_isClosing)
				return;

			ShowStatus(
				VoiceSettingsMessages.StatusTitle,
				VoiceConfirmationResultText.StatusFor(closed),
				VoiceConfirmationResultText.IsSuccess(closed) ? InfoBarSeverity.Success
					: VoiceConfirmationResultText.IsWarning(closed) ? InfoBarSeverity.Warning
					: InfoBarSeverity.Informational);
		}
		catch (OperationCanceledException) when (_isClosing || _shutdownCts.IsCancellationRequested)
		{
			// The window is closing; there is nobody left to tell.
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("Voice settings command", ex);
			ReportVoiceSettingsFailure(ErrorDialogMessage.ForException(ex, ErrorLogger.PrimaryLogPath));
		}
		finally
		{
			_voiceSettingsCommandRunning = false;
		}
	}

	private void ReportVoiceSettingsFailure(string message)
	{
		BeepPlayer.Play(BeepType.Failure);
		ShowStatus(VoiceSettingsMessages.StatusTitle, message, InfoBarSeverity.Warning);
	}

	/// <summary>
	/// Enables <b>Undo last voice settings change</b> only when there is a backup to restore.
	/// Checked each time the menu opens, because a backup can appear or go at any time.
	/// </summary>
	private void HamburgerMenu_Opening(object? sender, object e)
	{
		try
		{
			UndoVoiceSettingsMenuItem.IsEnabled = VoiceSettingsBackups.Newest() is not null;
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("Checking for a voice settings backup", ex);
			UndoVoiceSettingsMenuItem.IsEnabled = false;
		}
	}

	/// <summary>
	/// Restores the newest voice settings backup, after asking. The backup is the whole
	/// settings file, so the question says that every change made since is undone too,
	/// including changes made in the Settings window and to API keys.
	/// </summary>
	private async void UndoVoiceSettingsMenuItem_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			if (VoiceSettingsBackups.Newest() is null)
			{
				ShowStatus(VoiceSettingsMessages.StatusTitle, VoiceSettingsMessages.NothingToUndo, InfoBarSeverity.Informational);
				return;
			}

			var dialog = new ContentDialog
			{
				Title = VoiceSettingsMessages.UndoTitle,
				Content = new TextBlock { Text = VoiceSettingsMessages.UndoQuestion, TextWrapping = TextWrapping.Wrap },
				PrimaryButtonText = VoiceSettingsMessages.UndoConfirm,
				CloseButtonText = VoiceSettingsMessages.UndoCancel,
				// Cancel, because undoing can take back changes made since, keys included.
				DefaultButton = ContentDialogButton.Close,
				XamlRoot = Content.XamlRoot,
			};
			AutomationProperties.SetName(dialog, VoiceSettingsMessages.UndoTitle);
			AutomationProperties.SetHelpText(dialog, VoiceSettingsMessages.UndoQuestion);

			if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary)
			{
				ShowStatus(VoiceSettingsMessages.StatusTitle, VoiceSettingsMessages.UndoCancelled, InfoBarSeverity.Informational);
				return;
			}

			var outcome = VoiceSettingsApplier.Undo();
			if (outcome.Succeeded)
			{
				ShowStatus(VoiceSettingsMessages.StatusTitle, VoiceSettingsMessages.Undone, InfoBarSeverity.Success);
				return;
			}

			ReportVoiceSettingsFailure(outcome.Problem ?? VoiceSettingsMessages.NothingToUndo);
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("Undoing a voice settings change", ex);
			ReportVoiceSettingsFailure(VoiceSettingsMessages.UndoFailed(ex.Message));
		}
	}

	private void DisposeVoiceSettingsHold()
	{
		_voiceSettingsHold?.Dispose();
		_voiceSettingsHoldTimer?.Dispose();
	}

	/// <summary>
	/// The hold host for the voice settings command: the dictation steps, except that a
	/// recording it starts is marked as a voice command, so its transcript goes to the
	/// command rather than into the transcript box or another app.
	/// </summary>
	private sealed class VoiceSettingsHoldHost : IHoldDictationHost
	{
		private readonly MainWindow _window;

		public VoiceSettingsHoldHost(MainWindow window) => _window = window;

		public DictationPressAction NextPressAction => _window._audioSessionManager.NextPressAction;

		public bool IsRecording => _window._audioSessionManager.IsRecording;

		public Task<bool> EnsureServiceSelectedAsync() => _window.EnsureSpeechServiceSelectedAsync();

		public Task<bool> WaitForMicrophoneAsync(CancellationToken holdReleased) =>
			_window._audioSessionManager.NextPressStartsRecording
				? _window.WaitForMicrophoneAsync(holdReleased)
				: Task.FromResult(true);

		public Task StartRecordingAsync(bool useLlmProcessing) => Press(RecordingPurpose.VoiceSettingsCommand);

		// The purpose given here is ignored on a stop: the one the recording started with
		// decides where its transcript goes.
		public Task StopAndTranscribeAsync(bool useLlmProcessing) => Press(RecordingPurpose.VoiceSettingsCommand);

		public Task DiscardRecordingAsync() => _window._audioSessionManager.DiscardRecordingAsync();

		// Reached when something else is running: a dictation, its transcription, or a model
		// step. The voice command never stops or cancels another recording.
		public Task PressToggleAsync(bool useLlmProcessing)
		{
			ReportFailure(VoiceSettingsMessages.Busy);
			return Task.CompletedTask;
		}

		public void ReportFailure(string message) => _window.ReportVoiceSettingsFailure(message);

		private Task Press(RecordingPurpose purpose) =>
			_window._audioSessionManager.StartStopRecordingAsync(
				_window._activeSpeechService!,
				useLlmProcessing: false,
				_window.GetActivePrompt(),
				llmPrompt: null,
				_window._shutdownCts.Token,
				purpose);
	}

	/// <summary>The microphones and voices the running app knows, for the voice settings engine.</summary>
	private sealed class MainWindowLiveChoices : ILiveSettingChoices
	{
		private readonly MainWindow _window;

		public MainWindowLiveChoices(MainWindow window) => _window = window;

		// The names the main window's microphone list shows, which is how the setting stores them.
		public IReadOnlyList<string> GetMicrophones() =>
			_window._audioDeviceManager.CaptureDeviceInfos.Select(d => d.FriendlyName).ToList();

		public IReadOnlyList<string> GetInstalledVoices()
		{
			try
			{
				return _window._textToSpeech.GetVoiceNames().ToList();
			}
			catch (Exception ex)
			{
				ErrorLogger.LogError("Listing voices for a voice settings command", ex);
				return Array.Empty<string>();
			}
		}
	}
}
