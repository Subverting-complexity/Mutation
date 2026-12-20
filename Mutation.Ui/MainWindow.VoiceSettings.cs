using System;
using System.Collections.Generic;
using System.Diagnostics;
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
	private SettingsBackupStore? _voiceSettingsRedoBackups;
	private VoiceSettingsApplier? _voiceSettingsApplier;
	private ILiveSettingChoices? _voiceSettingsLiveChoices;

	// True from the transcript arriving until the confirmation window has closed. UI thread only.
	private bool _voiceSettingsCommandRunning;

	// Set only while the AI model works out the change, so Escape or the shortcut can cancel
	// that step (issue #491). Linked to the shutdown token. UI thread only.
	private CancellationTokenSource? _voiceSettingsWorkCts;

	// Plays the soft "still working" sound while the AI step runs (issue #491).
	private DispatcherTimer? _voiceSettingsWaitTimer;
	private readonly Stopwatch _voiceSettingsWaitClock = new();
	private TimeSpan? _voiceSettingsWaitLastCue;

	private VoiceSettingsPhase VoiceSettingsPhaseNow =>
		_voiceSettingsWorkCts is not null ? VoiceSettingsPhase.WorkingOut
		: _voiceSettingsCommandRunning ? VoiceSettingsPhase.Confirming
		: VoiceSettingsPhase.Idle;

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

	// The copies saved just before each undo, in the same Backups folder (issue #492).
	private SettingsBackupStore VoiceSettingsRedoBackups =>
		_voiceSettingsRedoBackups ??= new SettingsBackupStore(
			_settingsManager.SettingsFilePath, TimeProvider.System, SettingsBackupStore.BeforeUndoKind);

	// The live-apply step is the one the Settings dialog runs after a save, so an accepted
	// change takes effect at once (issue #475).
	private VoiceSettingsApplier VoiceSettingsApplier =>
		_voiceSettingsApplier ??= new VoiceSettingsApplier(_settings, _settingsManager, VoiceSettingsReviewer, VoiceSettingsBackups, VoiceSettingsRedoBackups, ApplyLiveSettings);

	/// <summary>
	/// Listens for the voice settings shortcut, and for Escape, on the main window's own
	/// content. A key press reaches this only while focus is in the main window: not in
	/// another app, and not in the prompt editor or the confirmation window, which are separate
	/// windows. A dialog on the main window sits in a layer of its own, so the shortcut pressed
	/// in one is caught by <see cref="VoiceSettingsShortcutInDialog_KeyDown"/> instead.
	/// What each key does is decided by <see cref="VoiceSettingsKeyDecision"/> (issue #491).
	/// </summary>
	private void RootContent_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
	{
		if (e.Handled)
			return;

		bool control = IsDown(VirtualKey.Control);
		bool shift = IsDown(VirtualKey.Shift);
		bool alt = IsDown(VirtualKey.Menu);
		bool win = IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows);

		Hotkey? shortcut = VoiceSettingsShortcut();
		bool matchesShortcut = shortcut is not null
			&& MainWindowShortcutMatch.Matches(shortcut, e.Key, control, shift, alt, win);
		bool isEscape = e.Key == VirtualKey.Escape && !control && !shift && !alt && !win;

		var decision = VoiceSettingsKeyDecision.For(
			VoiceSettingsPhaseNow,
			isEscape,
			matchesShortcut,
			dialogOpen: _dialogQueue.IsBusy,
			isRepeat: e.KeyStatus.WasKeyDown);

		// Handled, so the key does not also reach a focused control or an access key.
		if (decision.Handled)
			e.Handled = true;

		switch (decision.Action)
		{
			case VoiceSettingsKeyAction.Start:
				_ = PressVoiceSettingsCommandAsync(shortcut!);
				break;
			case VoiceSettingsKeyAction.Cancel:
				CancelVoiceSettingsWork();
				break;
			case VoiceSettingsKeyAction.Busy:
				ReportVoiceSettingsFailure(VoiceSettingsMessages.Busy);
				break;
			case VoiceSettingsKeyAction.DialogOpen:
				// Said by the dialog's own listener, which runs after any control in the
				// dialog that uses the keys, such as a shortcut editor that is recording.
				// Saying it here too would say it twice, and before that control had its turn.
				break;
		}
	}

	/// <summary>
	/// Catches the voice settings shortcut pressed while a Mutation dialog is open, and says
	/// to close the dialog first, rather than doing nothing at all (issue #491). Added to each
	/// dialog by <see cref="ShowDialogCoreAsync"/>. It listens to the bubbling key event and not
	/// to handled ones, so a control in the dialog that uses the keys gets them first: a
	/// shortcut editor on the Hotkeys page that is recording Alt+A marks the key handled, and
	/// this never sees it. It never marks the key handled itself, for the same reason.
	/// </summary>
	private void VoiceSettingsShortcutInDialog_KeyDown(object sender, KeyRoutedEventArgs e)
	{
		try
		{
			if (e.Handled || _isClosing)
				return;

			Hotkey? shortcut = VoiceSettingsShortcut();
			if (shortcut is null)
				return;

			bool matchesShortcut = MainWindowShortcutMatch.Matches(shortcut, e.Key,
				control: IsDown(VirtualKey.Control),
				shift: IsDown(VirtualKey.Shift),
				alt: IsDown(VirtualKey.Menu),
				win: IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows));

			var decision = VoiceSettingsKeyDecision.For(
				VoiceSettingsPhaseNow,
				isEscape: false,
				matchesShortcut,
				dialogOpen: true,
				isRepeat: e.KeyStatus.WasKeyDown);

			if (decision.Action == VoiceSettingsKeyAction.DialogOpen)
				ReportVoiceSettingsFailure(VoiceSettingsMessages.DialogOpenAtStart);
		}
		catch (Exception ex)
		{
			// A key handler must never break the dialog it listens on.
			ErrorLogger.LogError("Voice settings shortcut in a dialog", ex);
		}
	}

	/// <summary>The voice settings shortcut, or null when it is turned off or cannot be read.</summary>
	private Hotkey? VoiceSettingsShortcut()
	{
		string? shortcutText = _settings.SpeechToTextSettings?.VoiceSettingsCommandHotKey;
		return !string.IsNullOrWhiteSpace(shortcutText) && Hotkey.TryParse(shortcutText, out Hotkey? shortcut)
			? shortcut
			: null;
	}

	/// <summary>
	/// Cancels the AI step of the voice settings command. The confirmation window never
	/// opens, so nothing is changed; <see cref="RunVoiceSettingsCommandAsync"/> says
	/// "Cancelled" once the step has stopped.
	/// </summary>
	private void CancelVoiceSettingsWork() => _voiceSettingsWorkCts?.Cancel();

	private static bool IsDown(VirtualKey key) =>
		(InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;

	private async Task PressVoiceSettingsCommandAsync(Hotkey shortcut)
	{
		try
		{
			if (_isClosing)
				return;

			// A dialog on the main window, such as Settings, has its own keys. The shortcut is
			// for the main window itself, so the user is told why nothing started.
			if (_dialogQueue.IsBusy)
			{
				ReportVoiceSettingsFailure(VoiceSettingsMessages.DialogOpenAtStart);
				return;
			}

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
		using var work = CancellationTokenSource.CreateLinkedTokenSource(_shutdownCts.Token);
		try
		{
			// Stays up until the confirmation window opens or the command fails: the model can
			// take far longer than the usual six seconds (issue #491).
			ShowStatus(VoiceSettingsMessages.StatusTitle, VoiceSettingsMessages.WorkingOut, InfoBarSeverity.Informational, autoDismiss: false);

			var command = new VoiceSettingsCommand(_llmService, VoiceSettingsReviewer, VoiceSettingsLiveChoices);
			VoiceSettingsCommandResult result;
			_voiceSettingsWorkCts = work;
			StartVoiceSettingsWaitCue();
			try
			{
				result = await command.WorkOutAsync(transcript, _settings, work.Token);
			}
			finally
			{
				_voiceSettingsWorkCts = null;
				StopVoiceSettingsWaitCue();
			}

			if (_isClosing)
				return;

			// Cancelled just as the model answered, or the service turned the cancel into a
			// failure of its own. The user asked to stop, so the window does not open.
			if (work.IsCancellationRequested)
			{
				ReportVoiceSettingsCancelled();
				return;
			}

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
				WindowNative.GetWindowHandle(this),
				OnVoiceSettingsReviewOpened);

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
		catch (OperationCanceledException) when (work.IsCancellationRequested)
		{
			ReportVoiceSettingsCancelled();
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

	// No failure beep: the user asked for this, and nothing went wrong.
	private void ReportVoiceSettingsCancelled() =>
		ShowStatus(VoiceSettingsMessages.StatusTitle, VoiceSettingsMessages.Cancelled, InfoBarSeverity.Informational);

	/// <summary>
	/// Runs once the confirmation window has opened (issue #491). The working status closes,
	/// and a short sound says the changes are ready. When Windows kept the window behind the
	/// app the user is in, the status says so and stays until the user acts on it, because the
	/// user may be listening from that other app.
	/// </summary>
	private void OnVoiceSettingsReviewOpened(bool cameToFront)
	{
		StopVoiceSettingsWaitCue();
		BeepPlayer.Play(BeepType.ReviewReady);

		if (!cameToFront)
		{
			ShowStatus(VoiceSettingsMessages.StatusTitle, VoiceSettingsMessages.ReadyBehind, InfoBarSeverity.Informational, autoDismiss: false);
			return;
		}

		// Only the working status: anything said since then is left for the user to hear.
		if (StatusInfoBar.IsOpen && StatusInfoBar.Message == VoiceSettingsMessages.WorkingOut)
		{
			_statusDismissTimer.Stop();
			StatusInfoBar.IsOpen = false;
		}
	}

	private void StartVoiceSettingsWaitCue()
	{
		if (_voiceSettingsWaitTimer is null)
		{
			_voiceSettingsWaitTimer = new DispatcherTimer { Interval = VoiceSettingsWaitCue.CheckInterval };
			_voiceSettingsWaitTimer.Tick += VoiceSettingsWaitTimer_Tick;
		}

		_voiceSettingsWaitLastCue = null;
		_voiceSettingsWaitClock.Restart();
		_voiceSettingsWaitTimer.Start();
	}

	private void StopVoiceSettingsWaitCue()
	{
		_voiceSettingsWaitTimer?.Stop();
		_voiceSettingsWaitClock.Reset();
	}

	private void VoiceSettingsWaitTimer_Tick(object? sender, object e)
	{
		TimeSpan elapsed = _voiceSettingsWaitClock.Elapsed;
		if (!VoiceSettingsWaitCue.ShouldPlay(elapsed, _voiceSettingsWaitLastCue))
			return;

		_voiceSettingsWaitLastCue = elapsed;
		BeepPlayer.Play(BeepType.Working);
	}

	/// <summary>
	/// Names the voice settings shortcut the user has set, each time the menu opens, so the
	/// menu item shows the shortcut that works now (issue #491).
	/// </summary>
	private void UpdateVoiceSettingsMenuItemText()
	{
		try
		{
			VoiceSettingsMenuItem.Text = VoiceSettingsMenuText.For(_settings.SpeechToTextSettings?.VoiceSettingsCommandHotKey);
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("Naming the voice settings shortcut in the menu", ex);
		}
	}

	/// <summary>Opens the "Changing settings by voice" chapter of the user guide (issue #491).</summary>
	private async void VoiceSettingsMenuItem_Click(object sender, RoutedEventArgs e) =>
		await OpenGuidePageAsync(
			UserGuideLocator.LocateChapter(AppContext.BaseDirectory, UserGuideLocator.VoiceSettingsChapterFileName),
			"Opening Changing settings by voice in your browser.");

	/// <summary>
	/// Names the voice settings shortcut on its menu item. Undo and Redo stay enabled at all
	/// times and say when there is nothing to do: a greyed-out menu item is skipped by the
	/// arrow keys, so a screen reader user might never find it (issue #492).
	/// </summary>
	private void HamburgerMenu_Opening(object? sender, object e) => UpdateVoiceSettingsMenuItemText();

	/// <summary>
	/// Restores the newest voice settings backup, after asking. The backup is the whole
	/// settings file, so the question says that every change made since is undone too,
	/// including changes made in the Settings window and to API keys, and that Redo can put
	/// them back, because the current settings are saved first (issue #492).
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

	/// <summary>
	/// Puts back the settings from just before the last undo, at once (issue #492). It asks no
	/// question: the settings it replaces are saved first, so Undo can take a redo back.
	/// </summary>
	private void RedoVoiceSettingsMenuItem_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			if (VoiceSettingsRedoBackups.Newest() is null)
			{
				ShowStatus(VoiceSettingsMessages.StatusTitle, VoiceSettingsMessages.NothingToRedo, InfoBarSeverity.Informational);
				return;
			}

			var outcome = VoiceSettingsApplier.Redo();
			if (outcome.Succeeded)
			{
				ShowStatus(VoiceSettingsMessages.StatusTitle, VoiceSettingsMessages.Redone, InfoBarSeverity.Success);
				return;
			}

			ReportVoiceSettingsFailure(outcome.Problem ?? VoiceSettingsMessages.NothingToRedo);
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("Redoing a voice settings undo", ex);
			ReportVoiceSettingsFailure(VoiceSettingsMessages.RedoFailed(ex.Message));
		}
	}

	private void DisposeVoiceSettingsHold()
	{
		_voiceSettingsHold?.Dispose();
		_voiceSettingsHoldTimer?.Dispose();
		StopVoiceSettingsWaitCue();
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
