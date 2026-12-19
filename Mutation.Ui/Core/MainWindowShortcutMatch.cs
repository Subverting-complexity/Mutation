using Mutation.Ui.Services;
using Windows.System;

namespace Mutation.Ui.Core;

/// <summary>
/// Whether a key press in the main window is a main-window-only shortcut, such as the voice
/// settings command (issue #478). Pure, so the rule can be tested without a window.
/// <para>
/// The modifiers must match exactly. With a looser rule, Ctrl+Alt+A would also start the
/// Alt+A command, and a user who set up Ctrl+Alt+A for something else in another app would
/// start a recording in Mutation by surprise.
/// </para>
/// </summary>
internal static class MainWindowShortcutMatch
{
	public static bool Matches(Hotkey? shortcut, VirtualKey pressed, bool control, bool shift, bool alt, bool win)
	{
		if (shortcut is null || shortcut.Key == VirtualKey.None)
			return false;

		return pressed == shortcut.Key
			&& control == shortcut.Control
			&& shift == shortcut.Shift
			&& alt == shortcut.Alt
			&& win == shortcut.Win;
	}
}
