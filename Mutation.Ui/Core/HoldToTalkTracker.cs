using System;

namespace Mutation.Ui.Core;

/// <summary>
/// The press and release rules of a hold-to-talk recording. Pure: it is told about each
/// press, polled on each tick, and answers with what should happen. It never starts or stops
/// anything itself, so every rule can be tested without a microphone, a window or a timer.
/// </summary>
/// <remarks>
/// <para>
/// Windows reports only the press of a registered shortcut, never its release (issue #467).
/// So the release is found by asking, on every tick, whether any key of the shortcut is still
/// down. Polling rather than a low-level keyboard hook, because a hook sits at the same level
/// as ZoomText and is a far bigger change for one feature.
/// </para>
/// <para>
/// The release delay is measured on ticks rather than with a timer of its own. One timer
/// for the whole hold means one thing to stop, and a test can step time forward and call
/// <see cref="Tick"/> without a second timer to keep in step.
/// </para>
/// </remarks>
public sealed class HoldToTalkTracker
{
	private readonly TimeProvider _time;
	private readonly IKeyStateProbe _probe;
	private HoldChord? _chord;
	private HoldToTalkTimings _timings;
	private long _pressedAt;
	private long _releasedAt;

	public HoldToTalkTracker(TimeProvider time, IKeyStateProbe probe)
	{
		_time = time ?? throw new ArgumentNullException(nameof(time));
		_probe = probe ?? throw new ArgumentNullException(nameof(probe));
	}

	public HoldToTalkPhase Phase { get; private set; } = HoldToTalkPhase.Idle;

	/// <summary>Whether the hold recording, once stopped, runs the Auto-Run AI prompt.</summary>
	public bool UsesLlmProcessing { get; private set; }

	/// <summary>Whether the keys need polling: from the press until the hold is decided.</summary>
	public bool IsPolling => Phase != HoldToTalkPhase.Idle;

	/// <param name="recorderPlan">
	/// What a toggle press would do right now. Anything but a start means something else is
	/// running, and the hold press then acts on it as a toggle press would.
	/// </param>
	public HoldPressAction Press(HoldChord chord, bool useLlm, DictationPressAction recorderPlan, HoldToTalkTimings timings)
	{
		ArgumentNullException.ThrowIfNull(chord);

		switch (Phase)
		{
			// Holding never starts a second recording, and the other hold shortcut pressed
			// during a hold is ignored rather than stopping the first.
			case HoldToTalkPhase.WaitingForMicrophone:
			case HoldToTalkPhase.Holding:
				return HoldPressAction.Ignore;

			// Pressed again inside the release delay. The same recording goes on, measured
			// from the first press and keeping its first AI choice; only the keys to watch
			// follow the new press, so letting go of them is what ends it.
			case HoldToTalkPhase.ReleasePending:
				_chord = chord;
				Phase = HoldToTalkPhase.Holding;
				return HoldPressAction.ContinueRecording;
		}

		if (recorderPlan != DictationPressAction.StartRecording)
			return HoldPressAction.PassToToggle;

		_chord = chord;
		_timings = timings;
		UsesLlmProcessing = useLlm;
		_pressedAt = _time.GetTimestamp();
		Phase = HoldToTalkPhase.WaitingForMicrophone;
		return HoldPressAction.StartHold;
	}

	/// <summary>
	/// Moves a hold that was waiting for the microphone on to recording. False when the hold
	/// was given up in the meantime, by a release or by <see cref="Abandon"/>, and then
	/// nothing must start.
	/// </summary>
	public bool MicrophoneReady()
	{
		if (Phase != HoldToTalkPhase.WaitingForMicrophone)
			return false;

		Phase = HoldToTalkPhase.Holding;
		return true;
	}

	/// <summary>One poll of the keys.</summary>
	public HoldTickAction Tick()
	{
		if (Phase == HoldToTalkPhase.Idle || _chord is null)
			return HoldTickAction.None;

		long now = _time.GetTimestamp();

		// In the release delay only a new press of the shortcut resumes the recording, and
		// that arrives through Press. The keys are not read here: a modifier pressed on its
		// own, say Alt for the next shortcut, must not hold the recording open.
		if (Phase == HoldToTalkPhase.ReleasePending)
		{
			if (_time.GetElapsedTime(_releasedAt, now) < _timings.ReleaseDelay)
				return HoldTickAction.None;

			Reset();
			return HoldTickAction.StopAndTranscribe;
		}

		// Unknown is a release. Windows answers "up" for every key behind a locked screen,
		// and a recording that cannot tell whether it is wanted must not run on.
		if (_chord.Read(_probe) == KeyHoldReading.Held)
			return HoldTickAction.None;

		if (Phase == HoldToTalkPhase.WaitingForMicrophone)
		{
			Reset();
			return HoldTickAction.CancelMicrophoneWait;
		}

		// Press to release, without the release delay: a tap is a tap however long the
		// delay is set to.
		if (_time.GetElapsedTime(_pressedAt, now) < _timings.MinimumHold)
		{
			Reset();
			return HoldTickAction.DiscardTooShort;
		}

		if (_timings.ReleaseDelay <= TimeSpan.Zero)
		{
			Reset();
			return HoldTickAction.StopAndTranscribe;
		}

		_releasedAt = now;
		Phase = HoldToTalkPhase.ReleasePending;
		return HoldTickAction.None;
	}

	/// <summary>
	/// Lets go of the hold without deciding anything, for when a toggle press takes the
	/// recording over. Polling stops; the recording, if any, is the toggle's to stop.
	/// </summary>
	public void Abandon() => Reset();

	private void Reset()
	{
		Phase = HoldToTalkPhase.Idle;
		_chord = null;
	}
}
