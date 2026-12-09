using System;
using CognitiveSupport;

namespace Mutation.Ui.Core;

/// <summary>
/// The two hold-to-talk settings, clamped and turned into durations.
/// </summary>
/// <param name="ReleaseDelay">How long the recording runs on after every key is up.</param>
/// <param name="MinimumHold">The shortest press-to-release time that is not a tap.</param>
public readonly record struct HoldToTalkTimings(TimeSpan ReleaseDelay, TimeSpan MinimumHold)
{
	/// <summary>
	/// How often the keys are polled. Fast enough that the stop follows the release within a
	/// blink, slow enough to cost nothing while the user speaks.
	/// </summary>
	public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

	public static HoldToTalkTimings Defaults { get; } = From(null);

	/// <summary>
	/// Reads the settings, or the defaults when there are none, and clamps them the way the
	/// load does, so a value set in memory past the range is still safe here.
	/// </summary>
	public static HoldToTalkTimings From(SpeechToTextSettings? settings)
	{
		int delay = settings?.HoldReleaseDelayMilliseconds ?? SpeechToTextSettings.DefaultHoldReleaseDelayMilliseconds;
		int minimum = settings?.HoldMinimumMilliseconds ?? SpeechToTextSettings.DefaultHoldMinimumMilliseconds;

		return new HoldToTalkTimings(
			TimeSpan.FromMilliseconds(SpeechToTextSettings.ClampHoldReleaseDelay(delay)),
			TimeSpan.FromMilliseconds(SpeechToTextSettings.ClampHoldMinimum(minimum)));
	}
}
