using System;
using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>
/// When the soft "still working" sound plays while the AI model works out a voice settings
/// change (issue #491): first after a few seconds, then every few seconds.
/// </summary>
public class VoiceSettingsWaitCueTests
{
	[Theory]
	// elapsed seconds, last played seconds (-1 = never), expected
	[InlineData(0.0, -1.0, false)]
	[InlineData(3.9, -1.0, false)]
	[InlineData(4.0, -1.0, true)]
	[InlineData(4.2, -1.0, true)]
	[InlineData(7.9, 4.0, false)]
	[InlineData(8.0, 4.0, true)]
	[InlineData(8.1, 4.1, true)]
	[InlineData(60.0, 59.0, false)]
	public void Plays_first_after_four_seconds_and_then_every_four_seconds(double elapsedSeconds, double lastPlayedSeconds, bool expected)
	{
		TimeSpan? lastPlayed = lastPlayedSeconds < 0 ? null : TimeSpan.FromSeconds(lastPlayedSeconds);

		Assert.Equal(expected, VoiceSettingsWaitCue.ShouldPlay(TimeSpan.FromSeconds(elapsedSeconds), lastPlayed));
	}

	[Fact]
	public void A_long_wait_plays_one_sound_per_interval()
	{
		TimeSpan? lastPlayed = null;
		int played = 0;
		for (var elapsed = TimeSpan.Zero; elapsed <= TimeSpan.FromSeconds(20); elapsed += VoiceSettingsWaitCue.CheckInterval)
		{
			if (VoiceSettingsWaitCue.ShouldPlay(elapsed, lastPlayed))
			{
				played++;
				lastPlayed = elapsed;
			}
		}

		// At 4, 8, 12, 16 and 20 seconds.
		Assert.Equal(5, played);
	}
}
