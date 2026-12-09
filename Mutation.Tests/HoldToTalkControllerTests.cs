using Mutation.Ui.Core;
using Mutation.Ui.Services;
using static Mutation.Tests.FakeKeyStateProbe;

namespace Mutation.Tests;

/// <summary>
/// How the hold-to-talk controller carries out what the tracker decides (issue #467): what
/// it asks the window to do, in which order, and when the key polling runs.
/// </summary>
public class HoldToTalkControllerTests
{
	private readonly ManualTimeProvider _clock = new();
	private readonly FakeKeyStateProbe _keys = new();
	private readonly FakePollTimer _timer = new();
	private readonly FakeHoldDictationHost _host = new();
	private readonly HoldChord _altE;
	private HoldToTalkTimings _timings = HoldToTalkTimings.Defaults;
	private readonly HoldToTalkController _controller;

	public HoldToTalkControllerTests()
	{
		Assert.True(HoldChord.TryFrom(Hotkey.Parse("ALT+E"), out HoldChord? chord, out _));
		_altE = chord!;
		_controller = new HoldToTalkController(
			new HoldToTalkTracker(_clock, _keys), _timer, _host, () => _timings);
	}

	private Task Press(bool useLlm = false)
	{
		_keys.Press(Alt, E);
		return _controller.PressAsync(_altE, useLlm);
	}

	private void ReleaseAfter(int milliseconds)
	{
		_clock.AdvanceMilliseconds(milliseconds);
		_keys.ReleaseAll();
		_timer.Fire();
	}

	[Fact]
	public async Task A_normal_hold_starts_then_stops_and_transcribes_after_the_delay()
	{
		await Press(useLlm: true);
		Assert.Equal(new[] { true }, _host.StartFlags);

		ReleaseAfter(1000);
		Assert.Empty(_host.StopFlags);

		_clock.AdvanceMilliseconds(300);
		_timer.Fire();

		Assert.Equal(new[] { true }, _host.StopFlags);
		Assert.Equal(0, _host.DiscardCount);
	}

	[Fact]
	public async Task A_stop_waits_for_the_start_to_finish()
	{
		_timings = _timings with { ReleaseDelay = TimeSpan.Zero };
		_host.StartGate = new TaskCompletionSource();
		Task press = Press();

		ReleaseAfter(1000);
		Assert.Empty(_host.StopFlags);

		_host.StartGate.SetResult();
		await press;

		// The stop runs on its own continuation, which xunit's synchronisation context posts
		// rather than running inline, so it is given a moment to land.
		for (int i = 0; i < 100 && _host.StopFlags.Count == 0; i++)
			await Task.Delay(10);

		Assert.Equal(new[] { false }, _host.StopFlags);
	}

	[Fact]
	public async Task A_tap_is_discarded_with_a_message_and_never_transcribed()
	{
		await Press();
		ReleaseAfter(100);

		Assert.Equal(1, _host.DiscardCount);
		Assert.Empty(_host.StopFlags);
		Assert.Equal(new[] { HoldToTalkMessages.TooShort }, _host.Failures);
	}

	[Fact]
	public async Task Letting_go_while_waiting_for_the_microphone_starts_nothing_and_says_so()
	{
		_host.MicrophoneWait = new TaskCompletionSource<bool>();
		Task press = Press();
		Assert.Equal(HoldToTalkPhase.WaitingForMicrophone, _controller.Phase);

		ReleaseAfter(200);
		await press;

		Assert.True(_host.LastHoldReleasedToken.IsCancellationRequested);
		Assert.Equal(0, _host.StartCount);
		Assert.Equal(new[] { HoldToTalkMessages.CancelledBeforeMicrophone }, _host.Failures);
		Assert.False(_timer.IsRunning);
	}

	[Fact]
	public async Task The_keys_are_polled_only_while_a_hold_runs()
	{
		Assert.False(_timer.IsRunning);

		await Press();
		Assert.True(_timer.IsRunning);
		Assert.Equal(TimeSpan.FromMilliseconds(50), _timer.Interval);

		ReleaseAfter(1000);
		Assert.True(_timer.IsRunning);
		_clock.AdvanceMilliseconds(300);
		_timer.Fire();

		Assert.False(_timer.IsRunning);
	}

	[Fact]
	public async Task A_press_while_transcribing_is_handed_to_the_toggle()
	{
		_host.BusyWith = DictationPressAction.CancelTranscription;

		await Press(useLlm: true);

		Assert.Equal(new[] { true }, _host.TogglePresses);
		Assert.Equal(0, _host.StartCount);
		Assert.False(_timer.IsRunning);
	}

	[Fact]
	public async Task A_press_during_a_toggle_recording_is_handed_to_the_toggle()
	{
		_host.IsRecording = true;

		await Press();

		Assert.Equal(new[] { false }, _host.TogglePresses);
		Assert.Equal(0, _host.StartCount);
	}

	[Fact]
	public async Task A_toggle_press_during_a_hold_takes_the_recording_over()
	{
		await Press();

		Assert.False(await _controller.YieldToToggleAsync());
		Assert.False(_timer.IsRunning);

		ReleaseAfter(1000);
		_clock.AdvanceMilliseconds(300);
		_timer.Fire();

		Assert.Empty(_host.StopFlags);
		Assert.Equal(0, _host.DiscardCount);
	}

	[Fact]
	public async Task A_toggle_press_just_after_a_tap_waits_for_the_tap_to_be_thrown_away()
	{
		_host.StartGate = new TaskCompletionSource();
		Task press = Press();
		ReleaseAfter(100);

		Task<bool> toggle = _controller.YieldToToggleAsync();
		Assert.False(toggle.IsCompleted);

		_host.StartGate.SetResult();
		await press;

		Assert.False(await toggle);
		Assert.Equal(1, _host.DiscardCount);
	}

	[Fact]
	public async Task A_toggle_press_while_the_hold_waits_for_the_microphone_lets_the_start_go_ahead()
	{
		_host.MicrophoneWait = new TaskCompletionSource<bool>();
		Task press = Press();

		Assert.True(await _controller.YieldToToggleAsync());
		_host.MicrophoneWait.SetResult(true);
		await press;

		Assert.Equal(1, _host.StartCount);
		Assert.False(_timer.IsRunning);
	}

	[Fact]
	public async Task New_timings_apply_from_the_next_press()
	{
		await Press();
		ReleaseAfter(400);
		Assert.Equal(1, _host.DiscardCount);

		_timings = new HoldToTalkTimings(TimeSpan.Zero, TimeSpan.FromMilliseconds(300));
		await Press();
		ReleaseAfter(400);

		Assert.Equal(1, _host.DiscardCount);
		Assert.Single(_host.StopFlags);
	}

	[Fact]
	public async Task No_service_selected_starts_nothing()
	{
		_host.ServiceSelected = false;

		await Press();

		Assert.Equal(0, _host.StartCount);
		Assert.False(_timer.IsRunning);
		Assert.Equal(HoldToTalkPhase.Idle, _controller.Phase);
	}

	[Fact]
	public async Task A_start_that_fails_leaves_nothing_to_stop()
	{
		_host.StartOpensMicrophone = false;

		await Press();
		ReleaseAfter(100);

		Assert.False(_timer.IsRunning);
		Assert.Equal(HoldToTalkPhase.Idle, _controller.Phase);
		Assert.Equal(0, _host.DiscardCount);
		Assert.Empty(_host.Failures);
	}
}
