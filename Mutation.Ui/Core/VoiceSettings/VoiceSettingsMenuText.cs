using System;
using System.Globalization;
using System.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// The text of the main window's menu item for the voice settings command (issue #491). The
/// menu is the one place on the main window that shows the command, so it names the shortcut
/// the user has set, not the default.
/// </summary>
internal static class VoiceSettingsMenuText
{
	public const string TurnedOff = "Change settings by voice (shortcut turned off)";

	/// <summary>
	/// "ALT+A" gives "Change settings by voice (hold Alt+A)". Each part of the shortcut is
	/// written with a capital first letter, as Windows writes shortcuts in menus.
	/// </summary>
	public static string For(string? shortcutText)
	{
		if (string.IsNullOrWhiteSpace(shortcutText))
			return TurnedOff;

		string[] parts = shortcutText
			.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select(TitleCase)
			.ToArray();
		if (parts.Length == 0)
			return TurnedOff;

		return $"Change settings by voice (hold {string.Join("+", parts)})";
	}

	private static string TitleCase(string part) =>
		part.Length == 1
			? part.ToUpperInvariant()
			: char.ToUpperInvariant(part[0]) + part[1..].ToLower(CultureInfo.InvariantCulture);
}
