using System.Collections;
using System.Collections.Generic;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Walks a settings object and lists every setting the voice command may see: each value,
/// each list, and each list item, with denied settings left out entirely (issue #476). A
/// denied property is skipped before its value is read, so nothing under it, including a
/// key inside a list item, is ever reached.
/// </summary>
internal static class SettingsCatalogWalker
{
	/// <summary>Every visible value, list and list item, in the order the settings model declares them.</summary>
	public static IEnumerable<SettingTarget> Walk(object root) => WalkObject(root, null, null, null);

	/// <summary>
	/// The visible values at or under <paramref name="target"/>: the value itself, or every
	/// value inside a group of settings or a list item.
	/// </summary>
	public static IEnumerable<SettingTarget> ValuesUnder(SettingTarget target)
	{
		switch (target.Kind)
		{
			case SettingTargetKind.Value:
				yield return target;
				break;
			case SettingTargetKind.Section:
			case SettingTargetKind.ListItem:
				var value = target.CurrentValue;
				if (value is null)
					yield break;
				object? item = target.Kind == SettingTargetKind.ListItem ? value : target.EnclosingItem;
				var list = target.Kind == SettingTargetKind.ListItem ? target.Descriptor : target.EnclosingList;
				foreach (var found in WalkObject(value, target.Path, item, list))
				{
					if (found.Kind == SettingTargetKind.Value)
						yield return found;
				}
				break;
		}
	}

	private static IEnumerable<SettingTarget> WalkObject(
		object owner,
		SettingPath? prefix,
		object? enclosingItem,
		SettingDescriptor? enclosingList)
	{
		foreach (var descriptor in SettingDescriptor.PropertiesOf(owner.GetType()))
		{
			if (descriptor.IsDenied || descriptor.Kind == SettingKind.Unsupported)
				continue;

			SettingPath path = prefix?.Append(descriptor.Name) ?? SettingPath.Root(descriptor.Name);

			if (descriptor.IsValue)
			{
				if (descriptor.IsWritable)
					yield return new SettingTarget(SettingTargetKind.Value, path, owner, descriptor, null, enclosingItem, enclosingList);
				continue;
			}

			object? value = descriptor.Property.GetValue(owner);

			if (descriptor.Kind == SettingKind.List)
			{
				if (!descriptor.IsWritable && descriptor.IsArray)
					continue;

				yield return new SettingTarget(SettingTargetKind.List, path, owner, descriptor, null, enclosingItem, enclosingList);

				if (value is not IList list)
					continue;

				for (int i = 0; i < list.Count; i++)
				{
					object? item = list[i];
					if (item is null)
						continue;

					SettingPath itemPath = prefix?.Append(descriptor.Name, i) ?? SettingPath.Root(descriptor.Name, i);
					yield return new SettingTarget(SettingTargetKind.ListItem, itemPath, owner, descriptor, i, item, descriptor);

					foreach (var inner in WalkObject(item, itemPath, item, descriptor))
						yield return inner;
				}
				continue;
			}

			if (descriptor.Kind == SettingKind.Section && value is not null)
			{
				foreach (var inner in WalkObject(value, path, enclosingItem, enclosingList))
					yield return inner;
			}
		}
	}
}
