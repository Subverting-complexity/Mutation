using Mutation.Ui.Core;
using Mutation.Ui.Services;
using Windows.System;

namespace Mutation.Tests;

/// <summary>Which key presses in the main window start the voice settings command (issue #478).</summary>
public class MainWindowShortcutMatchTests
{
	private static readonly Hotkey AltA = Hotkey.Parse("ALT+A");

	[Fact]
	public void Alt_and_A_matches()
	{
		Assert.True(MainWindowShortcutMatch.Matches(AltA, VirtualKey.A, control: false, shift: false, alt: true, win: false));
	}

	[Theory]
	[InlineData(true, false, true, false)]
	[InlineData(false, true, true, false)]
	[InlineData(false, false, true, true)]
	[InlineData(false, false, false, false)]
	public void Any_other_set_of_modifiers_does_not(bool control, bool shift, bool alt, bool win)
	{
		Assert.False(MainWindowShortcutMatch.Matches(AltA, VirtualKey.A, control, shift, alt, win));
	}

	[Fact]
	public void Another_key_with_Alt_does_not()
	{
		Assert.False(MainWindowShortcutMatch.Matches(AltA, VirtualKey.S, control: false, shift: false, alt: true, win: false));
	}

	[Fact]
	public void No_shortcut_matches_nothing()
	{
		Assert.False(MainWindowShortcutMatch.Matches(null, VirtualKey.A, control: false, shift: false, alt: true, win: false));
	}
}
