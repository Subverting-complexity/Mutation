using System.Linq;
using CognitiveSupport;

namespace Mutation.Tests;

/// <summary>
/// The two sounds of the voice settings command (issue #491): the soft tick that repeats while
/// the AI model works, and the tone when the confirmation window opens. Each must be told apart
/// from every other beep by ear, because the user may be in another app and not looking.
/// </summary>
public class VoiceSettingsBeepTests
{
	[Theory]
	[InlineData(BeepType.Working)]
	[InlineData(BeepType.ReviewReady)]
	public void Has_a_default_sound_that_synthesizes(BeepType type)
	{
		Assert.NotEmpty(BeepPlayer.GetDefaultSequence(type));
		Assert.NotEmpty(BeepToneSynthesizer.SynthesizeWav(BeepPlayer.GetDefaultSequence(type)));
	}

	[Theory]
	[InlineData(BeepType.Working)]
	[InlineData(BeepType.ReviewReady)]
	public void Sounds_unlike_every_other_beep(BeepType type)
	{
		var sound = BeepPlayer.GetDefaultSequence(type);

		foreach (BeepType other in Enum.GetValues<BeepType>().Where(t => t != type))
			Assert.NotEqual(BeepPlayer.GetDefaultSequence(other), sound);
	}

	[Fact]
	public void Every_beep_type_has_a_default_sound()
	{
		// GetDefaultSequence throws on a type that was added to the enum and nowhere else.
		foreach (BeepType type in Enum.GetValues<BeepType>())
			Assert.NotEmpty(BeepPlayer.GetDefaultSequence(type));
	}

	// It repeats for as long as the model takes, so it is short and quiet-sounding: one low,
	// brief tone, lower than every beep that reports a finished action.
	[Fact]
	public void The_working_tick_is_one_short_low_tone()
	{
		var working = BeepPlayer.GetDefaultSequence(BeepType.Working);

		Assert.Single(working);
		Assert.True(working[0].Duration <= 50);
		Assert.True(working[0].Frequency < BeepPlayer.DefaultStartFrequency);
		Assert.True(working[0].Frequency < BeepPlayer.GetDefaultSequence(BeepType.Success).Min(tone => tone.Frequency));
	}

	// One tone where Success has two, so "ready to review" is not heard as "changes made".
	[Fact]
	public void The_review_ready_tone_is_a_single_tone_unlike_the_two_tone_success_beep()
	{
		Assert.Single(BeepPlayer.GetDefaultSequence(BeepType.ReviewReady));
		Assert.True(BeepPlayer.GetDefaultSequence(BeepType.Success).Count > 1);
	}
}
