using System;
using System.Collections.Generic;
using System.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// The label and the two values one accepted change shows as a row in the confirmation
/// window (issue #477): the value now on the left, the value after the change on the right,
/// and the Settings window page the setting is on (issue #490).
/// <para>
/// A list item is written one setting to a line, for example "Name: Shorten". Only the
/// settings a voice command may read are written. A denied setting, such as a speech
/// service's API key, is skipped before its value is read, as the engine does when it builds
/// what it sends to the AI model, so removing a service cannot put its key on screen.
/// </para>
/// </summary>
internal static class SettingChangeRowText
{
	public const string NewItem = "New item";

	public const string ItemRemoved = "Item removed";

	public static AcceptedSettingChange ForSet(ProposedSettingChange proposal, string summary, SettingTarget target, object? newValue) =>
		new(proposal, summary,
			Sentence(SettingDisplayName.Of(target)),
			target.Path.ToString(),
			SettingValueText.Of(target.CurrentValue),
			SettingValueText.Of(newValue),
			SettingSectionName.Of(target));

	/// <param name="item">The list item being removed, resolved against the current settings.</param>
	public static AcceptedSettingChange ForRemove(ProposedSettingChange proposal, string summary, SettingTarget item) =>
		new(proposal, summary,
			Sentence(WithoutArticle(SettingDisplayName.Of(item))),
			item.Path.ToString(),
			ItemDetails(item.Descriptor.ItemType, item.CurrentValue),
			ItemRemoved,
			SettingSectionName.Of(item));

	/// <param name="fields">The settings the new item is given, in the order the AI model sent them.</param>
	public static AcceptedSettingChange ForAdd(
		ProposedSettingChange proposal,
		string summary,
		SettingTarget list,
		string itemKind,
		string? itemName,
		IReadOnlyList<(SettingDescriptor Field, object? Value)> fields)
	{
		string label = string.IsNullOrWhiteSpace(itemName)
			? $"New {itemKind}"
			: $"New {itemKind} \"{itemName.Trim()}\"";
		string details = fields.Count == 0
			? SettingValueText.Empty
			: string.Join(Environment.NewLine, fields.Select(f => Line(f.Field, f.Value)));
		return new(proposal, summary, label, list.Path.ToString(), NewItem, details, SettingSectionName.Of(list));
	}

	/// <summary>Every setting of the item a voice command may read, one to a line.</summary>
	public static string ItemDetails(Type? itemType, object? item)
	{
		if (itemType is null || item is null)
			return SettingValueText.Empty;

		var lines = SettingDescriptor.PropertiesOf(itemType)
			.Where(d => !d.IsDenied && d.IsValue)
			.Select(d => Line(d, d.Property.GetValue(item)))
			.ToList();
		return lines.Count == 0 ? SettingValueText.Empty : string.Join(Environment.NewLine, lines);
	}

	/// <summary>"rate" becomes "Rate".</summary>
	public static string Sentence(string text) =>
		text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

	private static string Line(SettingDescriptor field, object? value) =>
		$"{Sentence(SettingDisplayName.Words(field.Name))}: {SettingValueText.Of(value)}";

	private static string WithoutArticle(string name) =>
		name.StartsWith("the ", StringComparison.Ordinal) ? name[4..] : name;
}
