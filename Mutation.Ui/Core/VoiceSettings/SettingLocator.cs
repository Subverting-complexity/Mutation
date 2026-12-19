using System.Collections;
using System.Collections.Generic;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>The result of resolving a path: a target, or the reason there is none.</summary>
internal sealed record SettingLookup(SettingTarget? Target, string? Problem, bool IsDenied)
{
	public bool Found => Target is not null;
}

/// <summary>
/// Resolves a <see cref="SettingPath"/> against a settings object (issue #476). A denied
/// property stops the walk before its value is read, so a path that goes into or through a
/// denied setting never reaches the value.
/// </summary>
internal static class SettingLocator
{
	public static SettingLookup Find(object root, SettingPath path)
	{
		object? current = root;
		object? enclosingItem = null;
		SettingDescriptor? enclosingList = null;
		var canonical = new List<SettingPathSegment>();
		var segments = path.Segments;

		for (int i = 0; i < segments.Count; i++)
		{
			var segment = segments[i];
			bool isLast = i == segments.Count - 1;

			if (current is null)
				return Unknown(path);

			var descriptor = SettingDescriptor.Find(current.GetType(), segment.Property);
			if (descriptor is null)
				return Unknown(path);
			if (descriptor.IsDenied)
				return new SettingLookup(null, descriptor.Denied!.Reason, IsDenied: true);
			if (descriptor.Kind == SettingKind.Unsupported)
				return Unknown(path);

			object owner = current;
			object? value = descriptor.Property.GetValue(owner);

			if (segment.Index is int index)
			{
				if (descriptor.Kind != SettingKind.List || value is not IList list || index < 0 || index >= list.Count)
					return Unknown(path);

				canonical.Add(new SettingPathSegment(descriptor.Name, index));
				enclosingItem = list[index];
				enclosingList = descriptor;

				if (isLast)
				{
					return Found(new SettingTarget(SettingTargetKind.ListItem, SettingPath.From(canonical),
						owner, descriptor, index, enclosingItem, enclosingList));
				}

				current = enclosingItem;
				continue;
			}

			canonical.Add(new SettingPathSegment(descriptor.Name, null));

			if (isLast)
			{
				SettingTargetKind kind = descriptor.IsValue
					? SettingTargetKind.Value
					: descriptor.Kind == SettingKind.List ? SettingTargetKind.List : SettingTargetKind.Section;
				return Found(new SettingTarget(kind, SettingPath.From(canonical),
					owner, descriptor, null, enclosingItem, enclosingList));
			}

			if (descriptor.Kind != SettingKind.Section)
				return Unknown(path);

			current = value;
		}

		return Unknown(path);
	}

	private static SettingLookup Found(SettingTarget target) => new(target, null, IsDenied: false);

	private static SettingLookup Unknown(SettingPath path) =>
		new(null, VoiceSettingsMessages.UnknownPath(path.ToString()), IsDenied: false);
}
