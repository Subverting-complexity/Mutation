using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CognitiveSupport;
using Microsoft.UI.Xaml.Controls;
using Mutation.Ui.Core;
using Mutation.Ui.Services;

namespace Mutation.Ui;

// The hold-to-talk shortcuts (issue #467): record while the keys are held down. The rules
// live in HoldToTalkTracker and HoldToTalkController; this part only registers the shortcuts
// and lends the controller the dictation steps the toggle shortcut already uses.
public sealed partial class MainWindow : IHoldDictationHost
{
	private HoldToTalkController? _holdToTalk;
	private DispatcherQueuePollTimer? _holdToTalkTimer;

	// Built on first use, on the UI thread the hotkey callbacks are dispatched to.
	private HoldToTalkController HoldToTalk
	{
		get
		{
			if (_holdToTalk is null)
			{
				_holdToTalkTimer = new DispatcherQueuePollTimer(DispatcherQueue);
				_holdToTalk = new HoldToTalkController(
					new HoldToTalkTracker(TimeProvider.System, new Win32KeyStateProbe()),
					_holdToTalkTimer,
					this,
					() => HoldToTalkTimings.From(_settings.SpeechToTextSettings));
			}

			return _holdToTalk;
		}
	}

	/// <summary>
	/// Registers one hold shortcut. A blank value turns it off. A shortcut that is only a
	/// modifier key is refused here and reported in the same failure dialog as a clash, because
	/// its release could never be told apart from ordinary typing.
	/// </summary>
	private void RegisterHoldHotkey(
		HotkeyManager hk,
		List<HotkeyManager.HotkeyBindingFailure> failures,
		string description,
		string? hotkeyText,
		bool useLlmProcessing)
	{
		if (string.IsNullOrWhiteSpace(hotkeyText))
			return;

		// Text that does not parse is left to TryRegister, which reports it the way it
		// reports every other shortcut.
		HoldChord? chord = null;
		if (Hotkey.TryParse(hotkeyText, out Hotkey? parsed)
			&& !HoldChord.TryFrom(parsed, out chord, out string? reason))
		{
			failures.Add(new HotkeyManager.HotkeyBindingFailure(description, hotkeyText.Trim(), reason));
			return;
		}

		TryRegister(hk, failures, description, hotkeyText, () =>
		{
			if (chord is null)
				return;

			DispatcherQueue.TryEnqueue(async () => await HoldToTalk.PressAsync(chord, useLlmProcessing));
		});
	}

	private void DisposeHoldToTalk()
	{
		_holdToTalk?.Dispose();
		_holdToTalkTimer?.Dispose();
	}

	DictationPressAction IHoldDictationHost.NextPressAction => _audioSessionManager.NextPressAction;

	bool IHoldDictationHost.IsRecording => _audioSessionManager.IsRecording;

	Task<bool> IHoldDictationHost.EnsureServiceSelectedAsync() => EnsureSpeechServiceSelectedAsync();

	Task<bool> IHoldDictationHost.WaitForMicrophoneAsync(CancellationToken holdReleased) =>
		_audioSessionManager.NextPressStartsRecording
			? WaitForMicrophoneAsync(holdReleased)
			: Task.FromResult(true);

	Task IHoldDictationHost.StartRecordingAsync(bool useLlmProcessing) => PressDictationAsync(useLlmProcessing);

	Task IHoldDictationHost.StopAndTranscribeAsync(bool useLlmProcessing) => PressDictationAsync(useLlmProcessing);

	Task IHoldDictationHost.DiscardRecordingAsync() => _audioSessionManager.DiscardRecordingAsync();

	Task IHoldDictationHost.PressToggleAsync(bool useLlmProcessing) => StartStopSpeechToTextAsync(useLlmProcessing);

	void IHoldDictationHost.ReportFailure(string message)
	{
		BeepPlayer.Play(BeepType.Failure);
		ShowStatus("Speech to Text", message, InfoBarSeverity.Warning);
	}
}
