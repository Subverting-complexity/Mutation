using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using CognitiveSupport;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// The words a reason uses for a setting (issue #476). A built-in shortcut uses the label the
/// Hotkeys page shows. Any other setting uses its property name split into words, and a
/// setting inside a list item also names the item, for example "timeout seconds for the
/// speech service "Deepgram"".
/// </summary>
internal static class SettingDisplayName
{
	private static readonly ConcurrentDictionary<string, HotkeySpec?> CoreSpecs = new(StringComparer.Ordinal);

	public static string Of(SettingTarget target)
	{
		switch (target.Kind)
		{
			case SettingTargetKind.ListItem:
				return Item(target.EnclosingList!, target.EnclosingItem, target.Index ?? 0);
			case SettingTargetKind.List:
				return Words(target.Descriptor.Name) + " list";
		}

		var spec = CoreHotkeyFor(target);
		string own = spec is not null ? $"shortcut for {spec.SpokenName}" : Words(target.Descriptor.Name);

		if (target.EnclosingItem is null || target.EnclosingList is null)
			return own;

		int index = IndexOf(target);
		return $"{own} for {Item(target.EnclosingList, target.EnclosingItem, index)}";
	}

	/// <summary>
	/// "the speech service "Deepgram"", or "speech service 3" when the item has no name.
	/// </summary>
	public static string Item(SettingDescriptor list, object? item, int index)
	{
		string kind = ItemKind(list);
		string? name = ItemName(list, item);
		return string.IsNullOrWhiteSpace(name)
			? $"{kind} {index + 1}"
			: $"the {kind} \"{name.Trim()}\"";
	}

	public static string ItemKind(SettingDescriptor list) =>
		list.ItemType is null
			? "item"
			: SettingDescriptor.NameOf(list.ItemType)?.ItemName?.ItemKind ?? "item";

	public static string? ItemName(SettingDescriptor list, object? item)
	{
		if (item is null || list.ItemType is null)
			return null;
		var nameProperty = SettingDescriptor.NameOf(list.ItemType);
		return nameProperty?.Property.GetValue(item) as string;
	}

	/// <summary>
	/// The built-in shortcut in <see cref="CoreHotkeys.All"/> that reads the setting at this
	/// path, or null. Found by writing a marker into a blank settings object at the path and
	/// asking each shortcut's getter for it, so the match cannot drift from the Hotkeys page.
	/// </summary>
	public static HotkeySpec? CoreHotkeyFor(SettingTarget target)
	{
		if (target.Kind != SettingTargetKind.Value || target.Descriptor.Hotkey is null || target.EnclosingItem is not null)
			return null;

		return CoreSpecs.GetOrAdd(target.Path.ToString(), _ =>
		{
			var probe = new Settings
			{
				AudioSettings = new AudioSettings(),
				AzureComputerVisionSettings = new AzureComputerVisionSettings(),
				SpeechToTextSettings = new SpeechToTextSettings(),
				TextToSpeechSettings = new TextToSpeechSettings(),
			};
			var lookup = SettingLocator.Find(probe, target.Path);
			if (lookup.Target is null)
				return null;

			const string marker = "\u0001voice-settings-probe\u0001";
			lookup.Target.SetValue(marker);
			return CoreHotkeys.All.FirstOrDefault(spec => spec.Getter(probe) == marker);
		});
	}

	/// <summary>"MaxRetainedSessions" becomes "max retained sessions".</summary>
	public static string Words(string propertyName)
	{
		var builder = new StringBuilder(propertyName.Length + 8);
		for (int i = 0; i < propertyName.Length; i++)
		{
			char c = propertyName[i];
			bool startsWord = i > 0 && char.IsUpper(c)
				&& (char.IsLower(propertyName[i - 1])
					|| (i + 1 < propertyName.Length && char.IsLower(propertyName[i + 1]) && char.IsUpper(propertyName[i - 1])));
			if (startsWord)
				builder.Append(' ');
			builder.Append(char.ToLowerInvariant(c));
		}
		return builder.ToString();
	}

	private static int IndexOf(SettingTarget target)
	{
		var segments = target.Path.Segments;
		for (int i = segments.Count - 1; i >= 0; i--)
		{
			if (segments[i].Index is int index)
				return index;
		}
		return 0;
	}
}
