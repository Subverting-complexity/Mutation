using CognitiveSupport;
using Mutation.Ui.Core;

namespace Mutation.Tests;

public class HoldToTalkTimingsTests
{
	[Fact]
	public void The_defaults_are_a_300_ms_delay_and_a_500_ms_minimum()
	{
		var timings = HoldToTalkTimings.From(new SpeechToTextSettings());

		Assert.Equal(TimeSpan.FromMilliseconds(300), timings.ReleaseDelay);
		Assert.Equal(TimeSpan.FromMilliseconds(500), timings.MinimumHold);
		Assert.Equal(timings, HoldToTalkTimings.From(null));
	}

	[Theory]
	[InlineData(-5, 0, 0)]
	[InlineData(0, 0, 0)]
	[InlineData(2500, 9000, 2000)]
	public void Values_are_clamped_into_range(int delay, int minimum, int expectedDelay)
	{
		var timings = HoldToTalkTimings.From(new SpeechToTextSettings
		{
			HoldReleaseDelayMilliseconds = delay,
			HoldMinimumMilliseconds = minimum,
		});

		Assert.Equal(TimeSpan.FromMilliseconds(expectedDelay), timings.ReleaseDelay);
		Assert.Equal(TimeSpan.FromMilliseconds(Math.Clamp(minimum, 0, 5000)), timings.MinimumHold);
	}

	[Fact]
	public void The_keys_are_polled_every_50_ms()
	{
		Assert.Equal(TimeSpan.FromMilliseconds(50), HoldToTalkTimings.PollInterval);
	}
}
