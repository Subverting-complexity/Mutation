using System;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// When the soft "still working" sound plays while the AI model works out a voice settings
/// change (issue #491). The model can take much longer than a status line stays in mind, and
/// silence then sounds like a command that died. The first sound waits a few seconds, so a
/// quick answer plays nothing extra, and then it repeats at the same pace until the wait ends.
/// <para>
/// Pure, so the main window's timer only asks it and the timing can be tested.
/// </para>
/// </summary>
internal static class VoiceSettingsWaitCue
{
	/// <summary>How long after the AI step starts the first sound plays.</summary>
	public static readonly TimeSpan FirstAfter = TimeSpan.FromSeconds(4);

	/// <summary>The time between one sound and the next.</summary>
	public static readonly TimeSpan Every = TimeSpan.FromSeconds(4);

	/// <summary>How often the main window's timer asks. Short, so a sound is never late by much.</summary>
	public static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(250);

	/// <summary>True when the sound is due now.</summary>
	/// <param name="elapsed">Time since the AI step started.</param>
	/// <param name="lastPlayed">When the sound last played, as time since the AI step started, or null when it has not played yet.</param>
	public static bool ShouldPlay(TimeSpan elapsed, TimeSpan? lastPlayed) =>
		lastPlayed is { } last
			? elapsed - last >= Every
			: elapsed >= FirstAfter;
}
