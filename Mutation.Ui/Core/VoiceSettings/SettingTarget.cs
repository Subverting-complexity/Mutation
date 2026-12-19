using System.Collections;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>What a path points at.</summary>
internal enum SettingTargetKind
{
	/// <summary>One value, such as <c>TextToSpeechSettings.Rate</c>.</summary>
	Value,

	/// <summary>A whole list, such as <c>LlmSettings.Prompts</c>. An item is added here.</summary>
	List,

	/// <summary>One item of a list, such as <c>LlmSettings.Prompts[2]</c>. An item is removed here.</summary>
	ListItem,

	/// <summary>A group of settings, such as <c>TextToSpeechSettings</c>.</summary>
	Section,
}

/// <summary>
/// A path resolved against one settings object: the object that holds the property, the
/// property, and for a list item its index (issue #476).
/// </summary>
internal sealed class SettingTarget
{
	public SettingTarget(
		SettingTargetKind kind,
		SettingPath path,
		object owner,
		SettingDescriptor descriptor,
		int? index,
		object? enclosingItem,
		SettingDescriptor? enclosingList)
	{
		Kind = kind;
		Path = path;
		Owner = owner;
		Descriptor = descriptor;
		Index = index;
		EnclosingItem = enclosingItem;
		EnclosingList = enclosingList;
	}

	public SettingTargetKind Kind { get; }

	/// <summary>The path with each name spelled as the settings model spells it.</summary>
	public SettingPath Path { get; }

	/// <summary>The object that holds <see cref="Descriptor"/>.</summary>
	public object Owner { get; }

	public SettingDescriptor Descriptor { get; }

	/// <summary>The item's position, for <see cref="SettingTargetKind.ListItem"/> only.</summary>
	public int? Index { get; }

	/// <summary>The nearest list item that holds this setting, or the item itself. Null outside a list.</summary>
	public object? EnclosingItem { get; }

	/// <summary>The list that <see cref="EnclosingItem"/> belongs to.</summary>
	public SettingDescriptor? EnclosingList { get; }

	public object? CurrentValue
	{
		get
		{
			object? value = Descriptor.Property.GetValue(Owner);
			if (Index is int index && value is IList list)
				return list[index];
			return value;
		}
	}

	/// <summary>Writes a value setting. Only valid for <see cref="SettingTargetKind.Value"/>.</summary>
	public void SetValue(object? value) => Descriptor.Property.SetValue(Owner, value);
}
