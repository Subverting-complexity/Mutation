using System;
using System.Collections.Generic;
using CognitiveSupport;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Writes the two inputs the AI model receives (issue #476).
/// <list type="number">
/// <item>The catalogue: every setting path the model may use, without values, so it can
/// pick the ones the spoken instruction needs.</item>
/// <item>The current values of the paths it picked, with each setting's options and range,
/// so it can propose changes.</item>
/// </list>
/// Both are built only from <see cref="SettingsCatalogWalker"/> and
/// <see cref="SettingLocator"/>, which skip a denied setting before reading it, and a
/// value is written one setting at a time, never as a whole object. That is what keeps an
/// API key out of the text even when the model asks for a whole speech service.
/// </summary>
internal static class VoiceSettingsPromptJson
{
	private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
	{
		Converters = new List<JsonConverter> { new StringEnumConverter() },
	});

	public static JObject Catalogue(Settings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		var entries = new JArray();
		foreach (var target in SettingsCatalogWalker.Walk(settings))
		{
			var entry = new JObject
			{
				["path"] = target.Path.ToString(),
				["kind"] = KindWord(target),
			};

			switch (target.Kind)
			{
				case SettingTargetKind.List:
					entry["operations"] = new JArray("add", "remove");
					break;
				case SettingTargetKind.ListItem:
					AddName(entry, "name", SettingDisplayName.ItemName(target.Descriptor, target.EnclosingItem));
					break;
				default:
					if (target.EnclosingList is not null)
						AddName(entry, "item", SettingDisplayName.ItemName(target.EnclosingList, target.EnclosingItem));
					break;
			}

			entries.Add(entry);
		}

		return new JObject { ["settings"] = entries };
	}

	public static JObject CurrentValues(Settings settings, IEnumerable<string> requestedPaths, ILiveSettingChoices live)
	{
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(requestedPaths);
		ArgumentNullException.ThrowIfNull(live);

		var entries = new JArray();
		var unavailable = new JArray();
		var written = new HashSet<string>(StringComparer.Ordinal);

		foreach (string requested in requestedPaths)
		{
			if (!SettingPath.TryParse(requested, out var path))
			{
				unavailable.Add(new JObject
				{
					["path"] = requested ?? string.Empty,
					["reason"] = VoiceSettingsMessages.UnknownPath(requested ?? string.Empty),
				});
				continue;
			}

			var lookup = SettingLocator.Find(settings, path!);
			if (lookup.Target is null)
			{
				unavailable.Add(new JObject { ["path"] = path!.ToString(), ["reason"] = lookup.Problem });
				continue;
			}

			var target = lookup.Target;
			if (target.Kind == SettingTargetKind.List)
			{
				if (written.Add(target.Path.ToString()))
					entries.Add(ListEntry(target, settings, live));
				continue;
			}

			foreach (var value in SettingsCatalogWalker.ValuesUnder(target))
			{
				if (written.Add(value.Path.ToString()))
					entries.Add(ValueEntry(value, settings, live));
			}
		}

		var result = new JObject { ["settings"] = entries };
		if (unavailable.Count > 0)
			result["unavailable"] = unavailable;
		return result;
	}

	private static JObject ValueEntry(SettingTarget target, Settings settings, ILiveSettingChoices live)
	{
		var entry = new JObject
		{
			["path"] = target.Path.ToString(),
			["kind"] = KindWord(target),
			["value"] = ToToken(target.CurrentValue),
		};

		if (target.EnclosingList is not null)
			AddName(entry, "item", SettingDisplayName.ItemName(target.EnclosingList, target.EnclosingItem));

		// Shown so the model can tell the user, rather than propose a change that is refused.
		if (target.Descriptor.AddOnly is not null)
			entry["onlyWhenAdding"] = true;

		AddRules(entry, target, settings, live);
		return entry;
	}

	private static JObject ListEntry(SettingTarget target, Settings settings, ILiveSettingChoices live)
	{
		var items = new JArray();
		if (target.CurrentValue is System.Collections.IList list)
		{
			for (int i = 0; i < list.Count; i++)
			{
				var item = new JObject { ["index"] = i };
				AddName(item, "name", SettingDisplayName.ItemName(target.Descriptor, list[i]));
				items.Add(item);
			}
		}

		var entry = new JObject
		{
			["path"] = target.Path.ToString(),
			["kind"] = "list",
			["operations"] = new JArray("add", "remove"),
			["items"] = items,
		};

		// What a new item holds, with the values it starts with, so the model can add one
		// by naming only what the user asked for.
		Type itemType = target.Descriptor.ItemType!;
		object? blank = itemType.GetConstructor(Type.EmptyTypes) is null ? null : Activator.CreateInstance(itemType);
		if (blank is not null)
		{
			var fields = new JArray();
			foreach (var field in SettingDescriptor.PropertiesOf(itemType))
			{
				if (field.IsDenied || !field.IsValue || !field.IsWritable)
					continue;

				var fieldTarget = new SettingTarget(SettingTargetKind.Value, target.Path.Append(field.Name),
					blank, field, null, blank, target.Descriptor);
				var fieldEntry = new JObject
				{
					["name"] = field.Name,
					["kind"] = KindWord(fieldTarget),
					["startsAs"] = ToToken(field.Property.GetValue(blank)),
				};
				if (field.ItemName is { Required: true })
					fieldEntry["required"] = true;
				AddRules(fieldEntry, fieldTarget, settings, live);
				fields.Add(fieldEntry);
			}
			entry["newItemFields"] = fields;
		}

		return entry;
	}

	private static void AddRules(JObject entry, SettingTarget target, Settings settings, ILiveSettingChoices live)
	{
		var descriptor = target.Descriptor;

		var options = SettingChoices.For(target, settings, live);
		if (options is not null)
			entry["options"] = new JArray(options);

		if (descriptor.Range is { } range)
		{
			entry["minimum"] = range.Minimum;
			entry["maximum"] = range.Maximum;
		}

		if (descriptor.CanBeEmpty)
			entry["canBeEmpty"] = true;
	}

	private static void AddName(JObject entry, string key, string? name)
	{
		if (!string.IsNullOrWhiteSpace(name))
			entry[key] = name;
	}

	private static JToken ToToken(object? value) =>
		value is null ? JValue.CreateNull() : JToken.FromObject(value, Serializer);

	private static string KindWord(SettingTarget target) => target.Kind switch
	{
		SettingTargetKind.List => "list",
		SettingTargetKind.ListItem => "list item",
		SettingTargetKind.Section => "group",
		_ => target.Descriptor.Kind switch
		{
			SettingKind.Number => "number",
			SettingKind.YesNo => "yes/no",
			SettingKind.Choice => "choice",
			SettingKind.Hotkey => "shortcut",
			SettingKind.ChoiceList => "choice list",
			_ => "text",
		},
	};
}
