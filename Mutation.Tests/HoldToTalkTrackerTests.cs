using Mutation.Ui.Core;
using Mutation.Ui.Services;
using static Mutation.Tests.FakeKeyStateProbe;

namespace Mutation.Tests;

/// <summary>
/// The press and release rules of the hold-to-talk shortcuts (issue #467), driven with a
/// keyboard and a clock the test controls. Each test holds Alt+E unless it says otherwise,
/// with the default timings: a 300 ms release delay and a 500 ms minimum hold.
/// </summary>
public class HoldToTalkTrackerTests
{
	private static readonly HoldToTalkTimings DefaultTimings = new(
		TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(500));

	private readonly ManualTimeProvider _clock = new();
	private readonly FakeKeyStateProbe _keys = new();
	private readonly HoldToTalkTracker _tracker;
	private readonly HoldChord _altE = ChordFor("ALT+E");

	public HoldToTalkTrackerTests()
	{
		_tracker = new HoldToTalkTracker(_clock, _keys);
	}

	private static HoldChord ChordFor(string text)
	{
		Assert.True(HoldChord.TryFrom(Hotkey.Parse(text), out HoldChord? chord, out _));
		return chord!;
	}

	// Presses Alt+E with nothing running and lets the microphone open straight away.
	private void StartHolding(HoldToTalkTimings? timings = null)
	{
		_keys.Press(Alt, E);
		Assert.Equal(HoldPressAction.StartHold,
			_tracker.Press(_altE, useLlm: false, DictationPressAction.StartRecording, timings ?? DefaultTimings));
		Assert.True(_tracker.MicrophoneReady());
	}

	[Fact]
	public void A_short_tap_is_discarded()
	{
		StartHolding();
		_clock.AdvanceMilliseconds(200);
		_keys.ReleaseAll();

		Assert.Equal(HoldTickAction.DiscardTooShort, _tracker.Tick());
		Assert.Equal(HoldToTalkPhase.Idle, _tracker.Phase);
	}

	[Fact]
	public void A_normal_hold_stops_once_the_release_delay_has_passed()
	{
		StartHolding();
		_clock.AdvanceMilliseconds(2000);
		Assert.Equal(HoldTickAction.None, _tracker.Tick());

		_keys.ReleaseAll();
		Assert.Equal(HoldTickAction.None, _tracker.Tick());
		Assert.Equal(HoldToTalkPhase.ReleasePending, _tracker.Phase);

		_clock.AdvanceMilliseconds(299);
		Assert.Equal(HoldTickAction.None, _tracker.Tick());

		_clock.AdvanceMilliseconds(1);
		Assert.Equal(HoldTickAction.StopAndTranscribe, _tracker.Tick());
		Assert.False(_tracker.IsPolling);
	}

	[Fact]
	public void With_no_release_delay_the_hold_stops_at_the_release()
	{
		StartHolding(DefaultTimings with { ReleaseDelay = TimeSpan.Zero });
		_clock.AdvanceMilliseconds(1000);
		_keys.ReleaseAll();

		Assert.Equal(HoldTickAction.StopAndTranscribe, _tracker.Tick());
	}

	[Fact]
	public void Letting_go_of_the_letter_before_Alt_keeps_recording()
	{
		StartHolding();
		_clock.AdvanceMilliseconds(1000);

		_keys.Release(E);
		Assert.Equal(HoldTickAction.None, _tracker.Tick());
		Assert.Equal(HoldToTalkPhase.Holding, _tracker.Phase);

		_clock.AdvanceMilliseconds(1000);
		Assert.Equal(HoldTickAction.None, _tracker.Tick());
		Assert.Equal(HoldToTalkPhase.Holding, _tracker.Phase);

		_keys.Release(Alt);
		Assert.Equal(HoldTickAction.None, _tracker.Tick());
		Assert.Equal(HoldToTalkPhase.ReleasePending, _tracker.Phase);
	}

	[Fact]
	public void Pressing_again_inside_the_release_delay_continues_the_same_recording()
	{
		StartHolding();
		_clock.AdvanceMilliseconds(1000);
		_keys.ReleaseAll();
		_tracker.Tick();

		_clock.AdvanceMilliseconds(100);
		_keys.Press(Alt, E);
		Assert.Equal(HoldPressAction.ContinueRecording,
			_tracker.Press(_altE, useLlm: true, DictationPressAction.StopAndTranscribe, DefaultTimings));

		_clock.AdvanceMilliseconds(1000);
		Assert.Equal(HoldTickAction.None, _tracker.Tick());
		Assert.Equal(HoldToTalkPhase.Holding, _tracker.Phase);
		// The recording keeps the AI choice it started with.
		Assert.False(_tracker.UsesLlmProcessing);
	}

	[Fact]
	public void A_modifier_pressed_on_its_own_inside_the_release_delay_does_not_resume()
	{
		StartHolding();
		_clock.AdvanceMilliseconds(1000);
		_keys.ReleaseAll();
		_tracker.Tick();

		_keys.Press(Alt);
		_clock.AdvanceMilliseconds(300);

		Assert.Equal(HoldTickAction.StopAndTranscribe, _tracker.Tick());
	}

	[Fact]
	public void Letting_go_while_waiting_for_the_microphone_cancels_the_wait()
	{
		_keys.Press(Alt, E);
		_tracker.Press(_altE, useLlm: false, DictationPressAction.StartRecording, DefaultTimings);
		Assert.Equal(HoldToTalkPhase.WaitingForMicrophone, _tracker.Phase);

		_clock.AdvanceMilliseconds(2000);
		Assert.Equal(HoldTickAction.None, _tracker.Tick());

		_keys.ReleaseAll();
		Assert.Equal(HoldTickAction.CancelMicrophoneWait, _tracker.Tick());
		Assert.Equal(HoldToTalkPhase.Idle, _tracker.Phase);
	}

	[Fact]
	public void A_microphone_that_is_ready_after_a_cancelled_wait_starts_nothing()
	{
		_keys.Press(Alt, E);
		_tracker.Press(_altE, useLlm: false, DictationPressAction.StartRecording, DefaultTimings);
		_keys.ReleaseAll();
		_tracker.Tick();

		Assert.False(_tracker.MicrophoneReady());
	}

	[Theory]
	[InlineData(DictationPressAction.CancelTranscription)]
	[InlineData(DictationPressAction.TranscriptionAlreadyStopping)]
	[InlineData(DictationPressAction.CancelLlmProcessing)]
	[InlineData(DictationPressAction.LlmAlreadyStopping)]
	public void A_press_while_transcribing_or_running_the_AI_step_acts_as_a_toggle_press(DictationPressAction busy)
	{
		_keys.Press(Alt, E);

		Assert.Equal(HoldPressAction.PassToToggle, _tracker.Press(_altE, useLlm: false, busy, DefaultTimings));
		Assert.False(_tracker.IsPolling);
	}

	[Fact]
	public void A_press_during_a_toggle_recording_acts_as_a_toggle_press()
	{
		_keys.Press(Alt, E);

		Assert.Equal(HoldPressAction.PassToToggle,
			_tracker.Press(_altE, useLlm: false, DictationPressAction.StopAndTranscribe, DefaultTimings));
		Assert.False(_tracker.IsPolling);
	}

	[Fact]
	public void Holding_the_keys_never_starts_a_second_recording()
	{
		_keys.Press(Alt, E);
		_tracker.Press(_altE, useLlm: false, DictationPressAction.StartRecording, DefaultTimings);
		Assert.Equal(HoldPressAction.Ignore,
			_tracker.Press(_altE, useLlm: false, DictationPressAction.StartRecording, DefaultTimings));

		_tracker.MicrophoneReady();
		Assert.Equal(HoldPressAction.Ignore,
			_tracker.Press(_altE, useLlm: false, DictationPressAction.StopAndTranscribe, DefaultTimings));
		Assert.Equal(HoldPressAction.Ignore,
			_tracker.Press(ChordFor("ALT+U"), useLlm: true, DictationPressAction.StopAndTranscribe, DefaultTimings));
	}

	[Fact]
	public void Keys_that_cannot_be_read_count_as_released()
	{
		StartHolding();
		_clock.AdvanceMilliseconds(1000);
		_keys.Release(Alt);
		_keys.MakeUnreadable(E);

		Assert.Equal(HoldTickAction.None, _tracker.Tick());
		Assert.Equal(HoldToTalkPhase.ReleasePending, _tracker.Phase);
	}

	[Theory]
	[InlineData(450, true)]
	[InlineData(499, true)]
	[InlineData(500, false)]
	public void The_minimum_hold_is_measured_from_press_to_release_without_the_delay(int heldFor, bool discarded)
	{
		StartHolding();
		_clock.AdvanceMilliseconds(heldFor);
		_keys.ReleaseAll();

		Assert.Equal(discarded ? HoldTickAction.DiscardTooShort : HoldTickAction.None, _tracker.Tick());
	}

	[Fact]
	public void With_no_minimum_a_hold_is_never_discarded()
	{
		StartHolding(new HoldToTalkTimings(TimeSpan.Zero, TimeSpan.Zero));
		_clock.AdvanceMilliseconds(10);
		_keys.ReleaseAll();

		Assert.Equal(HoldTickAction.StopAndTranscribe, _tracker.Tick());
	}

	[Fact]
	public void Abandoning_the_hold_stops_polling_and_decides_nothing()
	{
		StartHolding();
		_tracker.Abandon();
		_keys.ReleaseAll();

		Assert.False(_tracker.IsPolling);
		Assert.Equal(HoldTickAction.None, _tracker.Tick());
	}

	[Fact]
	public void The_AI_choice_of_the_press_is_kept_for_the_stop()
	{
		_keys.Press(Alt, E);
		_tracker.Press(_altE, useLlm: true, DictationPressAction.StartRecording, DefaultTimings);

		Assert.True(_tracker.UsesLlmProcessing);
	}
}
