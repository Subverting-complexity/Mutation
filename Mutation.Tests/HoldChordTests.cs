using Mutation.Ui.Core;
using Mutation.Ui.Services;

namespace Mutation.Tests;

/// <summary>
/// Which keys are polled for a hold shortcut, and how one poll is read (issue #467).
/// </summary>
public class HoldChordTests
{
	private const int Shift = 0x10;
	private const int Control = 0x11;
	private const int Alt = 0x12;
	private const int LeftWin = 0x5B;
	private const int RightWin = 0x5C;
	private const int E = 0x45;
	private const int F9 = 0x78;

	private static HoldChord ChordFor(string text)
	{
		Assert.True(HoldChord.TryFrom(Hotkey.Parse(text), out HoldChord? chord, out string? reason), reason);
		return chord!;
	}

	[Fact]
	public void Alt_E_polls_Alt_and_E()
	{
		Assert.Equal(new[] { E, Alt }, ChordFor("ALT+E").VirtualKeys);
	}

	[Fact]
	public void Every_modifier_is_polled_by_its_generic_key()
	{
		Assert.Equal(new[] { E, Control, Shift, Alt }, ChordFor("CTRL+SHIFT+ALT+E").VirtualKeys);
	}

	[Fact]
	public void Win_polls_both_Windows_keys()
	{
		Assert.Equal(new[] { F9, LeftWin, RightWin }, ChordFor("WIN+F9").VirtualKeys);
	}

	[Fact]
	public void A_single_key_is_a_hold_shortcut()
	{
		Assert.Equal(new[] { F9 }, ChordFor("F9").VirtualKeys);
	}

	[Theory]
	[InlineData("RightControl")]
	[InlineData("LeftShift")]
	[InlineData("ALT+RightMenu")]
	[InlineData("LeftWindows")]
	public void A_modifier_key_on_its_own_is_refused(string text)
	{
		Assert.False(HoldChord.TryFrom(Hotkey.Parse(text), out HoldChord? chord, out string? reason));
		Assert.Null(chord);
		Assert.Equal("A modifier key on its own cannot be a hold shortcut.", reason);
	}

	[Fact]
	public void Any_key_down_reads_as_held()
	{
		var keys = new FakeKeyStateProbe();
		keys.Press(Alt);

		Assert.Equal(KeyHoldReading.Held, ChordFor("ALT+E").Read(keys));
	}

	[Fact]
	public void Every_key_up_reads_as_released()
	{
		Assert.Equal(KeyHoldReading.Released, ChordFor("ALT+E").Read(new FakeKeyStateProbe()));
	}

	[Fact]
	public void One_unreadable_key_and_none_down_reads_as_unknown()
	{
		var keys = new FakeKeyStateProbe();
		keys.MakeUnreadable(E);

		Assert.Equal(KeyHoldReading.Unknown, ChordFor("ALT+E").Read(keys));
	}

	[Fact]
	public void One_unreadable_key_and_one_down_reads_as_held()
	{
		var keys = new FakeKeyStateProbe();
		keys.MakeUnreadable(E);
		keys.Press(Alt);

		Assert.Equal(KeyHoldReading.Held, ChordFor("ALT+E").Read(keys));
	}
}
