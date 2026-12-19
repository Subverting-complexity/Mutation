using CognitiveSupport;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Whether a shortcut written by a voice change clashes with any other shortcut in the same
/// settings (issue #476). It compares against every setting marked as a shortcut, as the
/// settings will be once the whole set of changes is in, so two changes that swap two
/// shortcuts pass, and two changes that give two actions the same chord both fail.
/// <para>
/// The pairwise rule is <see cref="HotkeyConflictFinder"/>'s, so a voice change and the
/// Settings dialog agree on what a clash is: a chord held twice where at least one holder
/// claims it from Windows. Two sent keys never clash.
/// </para>
/// <para>
/// A main-window-only shortcut, such as the voice settings command, is also checked against
/// the main window's access keys (issue #478).
/// </para>
/// </summary>
internal static class VoiceHotkeyClash
{
	/// <summary>
	/// How the other holder is named in the reason, for example "Speak selection" or the
	/// prompt "Summarise", or null when there is no clash.
	/// </summary>
	public static string? FindClash(Settings candidate, SettingTarget target)
	{
		if (target.Descriptor.Hotkey is not { CheckClashes: true } mark)
			return null;
		if (target.CurrentValue is not string text || string.IsNullOrWhiteSpace(text))
			return null;

		// A main-window-only shortcut is pressed in the main window, where Alt and a letter
		// also press a button's access key (issue #478).
		if (mark.MainWindowOnly && MainWindowAccessKeys.HolderOf(text) is { } control)
			return control;

		var proposed = new HotkeyConflictFinder.ConfiguredHotkey(text, mark.Registers);

		foreach (var other in SettingsCatalogWalker.Walk(candidate))
		{
			if (other.Kind != SettingTargetKind.Value || other.Descriptor.Hotkey is not { CheckClashes: true } otherMark)
				continue;
			if (ReferenceEquals(other.Owner, target.Owner) && other.Descriptor.Property == target.Descriptor.Property)
				continue;
			if (other.CurrentValue is not string otherText || string.IsNullOrWhiteSpace(otherText))
				continue;

			var pair = new[] { new HotkeyConflictFinder.ConfiguredHotkey(otherText, otherMark.Registers), proposed };
			if (HotkeyConflictFinder.DuplicateIndexes(pair).Contains(1))
				return OwnerName(other);
		}

		return null;
	}

	private static string OwnerName(SettingTarget other)
	{
		var spec = SettingDisplayName.CoreHotkeyFor(other);
		if (spec is not null)
			return $"\"{spec.SpokenName}\"";

		if (other.EnclosingList is not null)
		{
			int index = 0;
			foreach (var segment in other.Path.Segments)
			{
				if (segment.Index is int i)
					index = i;
			}
			return SettingDisplayName.Item(other.EnclosingList, other.EnclosingItem, index);
		}

		return $"the {SettingDisplayName.Words(other.Descriptor.Name)} setting";
	}
}
