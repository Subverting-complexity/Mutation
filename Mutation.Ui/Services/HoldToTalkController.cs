using CognitiveSupport;
using Mutation.Ui.Core;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mutation.Ui.Services;

/// <summary>
/// Runs the hold-to-talk shortcuts (issue #467): starts a recording on the press, polls the
/// keys while it runs, and stops, discards or cancels it as <see cref="HoldToTalkTracker"/>
/// decides. Everything it does to the recording goes through <see cref="IHoldDictationHost"/>,
/// so a hold recording uses the very same steps as a toggle one.
/// </summary>
/// <remarks>
/// <para>
/// UI thread only. The presses arrive through the dispatcher and the ticks come from a
/// dispatcher timer, so the tracker is never touched from two threads at once.
/// </para>
/// <para>
/// A stop or a discard waits for the start to finish first. Opening the microphone takes a
/// moment, and a quick tap can be let go inside it. A stop sent then would reach the
/// recorder before it reported a live recording, be read as a press that starts one, and
/// leave a second recording running that nobody is holding.
/// </para>
/// </remarks>
internal sealed class HoldToTalkController : IDisposable
{
	private readonly HoldToTalkTracker _tracker;
	private readonly IPollTimer _timer;
	private readonly IHoldDictationHost _host;
	private readonly Func<HoldToTalkTimings> _timings;
	private CancellationTokenSource? _microphoneWait;
	private Task _start = Task.CompletedTask;
	private Task _discard = Task.CompletedTask;
	private bool _yieldedToToggle;
	private bool _disposed;

	/// <param name="timings">
	/// Read on each press, so a change saved in Settings applies to the next hold without
	/// a restart.
	/// </param>
	public HoldToTalkController(
		HoldToTalkTracker tracker,
		IPollTimer timer,
		IHoldDictationHost host,
		Func<HoldToTalkTimings> timings)
	{
		_tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
		_timer = timer ?? throw new ArgumentNullException(nameof(timer));
		_host = host ?? throw new ArgumentNullException(nameof(host));
		_timings = timings ?? throw new ArgumentNullException(nameof(timings));
	}

	public HoldToTalkPhase Phase => _tracker.Phase;

	/// <summary>A press of a hold shortcut.</summary>
	public async Task PressAsync(HoldChord chord, bool useLlmProcessing)
	{
		ArgumentNullException.ThrowIfNull(chord);
		if (_disposed)
			return;

		try
		{
			if (_tracker.Phase == HoldToTalkPhase.Idle)
			{
				// A tap still being thrown away, or a start still opening the microphone, is
				// let finish first, so this press is judged against where the recorder ends
				// up rather than the middle of a change.
				await WaitQuietlyAsync(_discard);
				await WaitQuietlyAsync(_start);

				// Before the press is taken, as the toggle does. Asked later, the dialog it
				// can show would stay open while the user lets go, and they would hear that
				// the recording was cancelled for a reason that has nothing to do with it.
				if (_tracker.Phase == HoldToTalkPhase.Idle && !await _host.EnsureServiceSelectedAsync())
					return;
			}

			HoldPressAction action = _tracker.Press(chord, useLlmProcessing, _host.NextPressAction, _timings());
			switch (action)
			{
				case HoldPressAction.PassToToggle:
					await _host.PressToggleAsync(useLlmProcessing);
					return;

				case HoldPressAction.StartHold:
					_yieldedToToggle = false;
					_timer.Start(HoldToTalkTimings.PollInterval, OnTick);
					_start = StartAsync(useLlmProcessing);
					await _start;
					return;
			}
		}
		catch (Exception ex)
		{
			GiveUp();
			Report(ex);
		}
	}

	/// <summary>
	/// Called at the start of a toggle press (shortcut or Record button). The toggle takes
	/// over: the hold stops watching the keys, and its recording is the toggle's to stop.
	/// </summary>
	/// <returns>
	/// True when the press is used up here. That is the case while the hold still waits for
	/// the microphone: the start goes ahead, as a toggle recording, and a second start would
	/// only collide with it.
	/// </returns>
	public async Task<bool> YieldToToggleAsync()
	{
		switch (_tracker.Phase)
		{
			case HoldToTalkPhase.Idle:
				// A tap being thrown away may still be opening its recording. Let the discard
				// finish, or the toggle reads nothing running and starts a second recording on
				// top of it. Not _start: a start handed to the toggle can wait seconds for the
				// microphone, and that case must answer at once.
				await WaitQuietlyAsync(_discard);
				return false;

			case HoldToTalkPhase.WaitingForMicrophone:
				_yieldedToToggle = true;
				GiveUp();
				return true;

			default:
				GiveUp();
				// So the toggle press reads a recording that has opened, and stops it,
				// rather than one still opening, which it would take for nothing running.
				await WaitQuietlyAsync(_start);
				return false;
		}
	}

	public void Dispose()
	{
		if (_disposed)
			return;

		_disposed = true;
		GiveUp();
		CancelMicrophoneWait();
	}

	private async Task StartAsync(bool useLlmProcessing)
	{
		// Not disposed: the release cancels it from a tick, and the wait's continuation can
		// run inline inside that Cancel call, so disposing here could pull it out from under
		// its own cancellation. It owns no timer or wait handle, so there is nothing to leak.
		var wait = new CancellationTokenSource();
		_microphoneWait = wait;
		try
		{
			if (!await _host.WaitForMicrophoneAsync(wait.Token))
			{
				// A release has already said why. Anything else (the window closing, a wait
				// that ran out) was reported by the wait itself.
				if (!wait.IsCancellationRequested)
					GiveUp();
				return;
			}

			// Let go during the wait: the tick has already told the user, and nothing starts.
			// Taken over by a toggle press during the wait: the start goes ahead for it.
			if (!_tracker.MicrophoneReady() && !_yieldedToToggle)
				return;

			if (_host.NextPressAction != DictationPressAction.StartRecording)
			{
				GiveUp();
				return;
			}

			await _host.StartRecordingAsync(useLlmProcessing);

			// The start reports its own failure. Without a recording there is nothing to
			// stop, and a later release must not announce a tap or a stop.
			if (!_host.IsRecording)
				GiveUp();
		}
		finally
		{
			if (ReferenceEquals(_microphoneWait, wait))
				_microphoneWait = null;
		}
	}

	private void OnTick()
	{
		// Read before the tick, which ends the hold it belongs to.
		bool useLlmProcessing = _tracker.UsesLlmProcessing;
		HoldTickAction action = _tracker.Tick();
		if (!_tracker.IsPolling)
			_timer.Stop();

		switch (action)
		{
			case HoldTickAction.CancelMicrophoneWait:
				CancelMicrophoneWait();
				_host.ReportFailure(HoldToTalkMessages.CancelledBeforeMicrophone);
				break;

			case HoldTickAction.DiscardTooShort:
				_discard = DiscardAsync();
				break;

			case HoldTickAction.StopAndTranscribe:
				_ = StopAsync(useLlmProcessing);
				break;
		}
	}

	private async Task DiscardAsync()
	{
		try
		{
			await WaitQuietlyAsync(_start);
			if (!_host.IsRecording)
				return;

			await _host.DiscardRecordingAsync();
			_host.ReportFailure(HoldToTalkMessages.TooShort);
		}
		catch (Exception ex)
		{
			Report(ex);
		}
	}

	private async Task StopAsync(bool useLlmProcessing)
	{
		try
		{
			await WaitQuietlyAsync(_start);
			if (!_host.IsRecording)
				return;

			await _host.StopAndTranscribeAsync(useLlmProcessing);
		}
		catch (Exception ex)
		{
			Report(ex);
		}
	}

	private void GiveUp()
	{
		_tracker.Abandon();
		_timer.Stop();
	}

	private void CancelMicrophoneWait()
	{
		try
		{
			_microphoneWait?.Cancel();
		}
		catch (ObjectDisposedException)
		{
			// The wait has already ended; there is nothing left to cancel.
		}
	}

	// The start reports its own failures, so a caller that only needs it to be over does
	// not report them a second time.
	private static async Task WaitQuietlyAsync(Task task)
	{
		try
		{
			await task;
		}
		catch
		{
		}
	}

	private void Report(Exception ex)
	{
		ErrorLogger.LogError("Hold to dictate", ex);
		_host.ReportFailure(ex.Message);
	}
}
