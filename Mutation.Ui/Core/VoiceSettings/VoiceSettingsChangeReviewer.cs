using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CognitiveSupport;
using CognitiveSupport.VoiceSettings;
using Mutation.Ui.Services;
using Mutation.Ui.Views.SettingsUi;
using Newtonsoft.Json.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Checks the changes the AI model proposed for one spoken instruction, and builds a copy of
/// the settings with the ones that pass (issue #476). The live settings are never touched.
/// <para>
/// The checks run in three passes, because some can only be answered once the other changes
/// in the same set are in:
/// </para>
/// <list type="number">
/// <item>Each change on its own, against the current settings: the path is known and not
/// denied, the value has the right type, a number is in range, a shortcut parses, and a
/// value from a fixed list is one of the options.</item>
/// <item>Each change against the settings with all the other surviving changes in: a
/// speech service or model name still exists, a reasoning level is ticked for the prompt's
/// model, and a shortcut clashes with nothing. A change that fails is dropped and the pass
/// runs again, because dropping it can change the answer for another.</item>
/// <item>The whole set: if the changes together leave a broken link, such as no model for a
/// prompt, none of them are accepted.</item>
/// </list>
/// <para>
/// A change refused in the first two passes affects nothing else in the set. Indexes in a
/// path always mean the list as it is now: values are set first, then items are removed from
/// the end of each list backwards, then new items are added at the end.
/// </para>
/// </summary>
internal sealed class VoiceSettingsChangeReviewer
{
	private readonly ILiveSettingChoices _live;

	public VoiceSettingsChangeReviewer(ILiveSettingChoices live)
	{
		_live = live ?? throw new ArgumentNullException(nameof(live));
	}

	public SettingsChangeReview Review(Settings live, ProposedChangeSet proposed)
	{
		ArgumentNullException.ThrowIfNull(live);
		ArgumentNullException.ThrowIfNull(proposed);

		var original = SettingsWorkingCopy.Clone(live);
		var information = new List<string>();
		foreach (string unresolved in proposed.Unresolved)
		{
			information.Add(string.IsNullOrWhiteSpace(unresolved)
				? VoiceSettingsMessages.UnresolvedFallback
				: unresolved.Trim());
		}

		var survivors = Prepare(original, proposed.Changes, information);

		// Pass 2. Each round drops at least one change or stops, so it ends.
		Settings candidate;
		while (true)
		{
			candidate = Build(original, survivors, out var written);
			var failed = new List<PreparedChange>();
			foreach (var change in survivors)
			{
				string? problem = written[change].Select(target => CheckInContext(candidate, target)).FirstOrDefault(p => p is not null);
				if (problem is not null)
				{
					information.Add(change is PreparedAdd add ? VoiceSettingsMessages.AddRefused(add.ItemKind, problem) : problem);
					failed.Add(change);
				}
			}

			if (failed.Count == 0)
				break;
			survivors = survivors.Except(failed).ToList();
		}

		// Pass 3.
		var introduced = SettingsLinkChecker.Introduced(original, candidate);
		if (introduced.Count > 0)
		{
			foreach (var link in introduced)
				information.Add(VoiceSettingsMessages.BrokenLink(link.Description));
			return new SettingsChangeReview(Array.Empty<AcceptedSettingChange>(), information, SettingsWorkingCopy.Clone(live));
		}

		var accepted = survivors.Select(c => c.Row).ToList();
		return new SettingsChangeReview(accepted, information, candidate);
	}

	// ---- Pass 1 -------------------------------------------------------------------------

	private List<PreparedChange> Prepare(Settings original, IReadOnlyList<ProposedSettingChange> changes, List<string> information)
	{
		var prepared = new List<PreparedChange>();
		var setPaths = new HashSet<string>(StringComparer.Ordinal);
		var removePaths = new HashSet<string>(StringComparer.Ordinal);

		foreach (var change in changes)
		{
			if (change is null)
				continue;

			if (!SettingPath.TryParse(change.Path, out var path))
			{
				information.Add(VoiceSettingsMessages.UnknownPath(change.Path ?? string.Empty));
				continue;
			}

			var lookup = SettingLocator.Find(original, path!);
			if (lookup.Target is null)
			{
				information.Add(lookup.Problem!);
				continue;
			}

			var target = lookup.Target;
			string name = SettingDisplayName.Of(target);
			string? problem;

			switch (change.Operation)
			{
				case SettingOperation.Set:
					if (target.Kind != SettingTargetKind.Value || !target.Descriptor.IsWritable)
					{
						information.Add(VoiceSettingsMessages.SetNeedsValue(name));
						continue;
					}
					if (target.Descriptor.AddOnly is { } addOnly)
					{
						information.Add(addOnly.Reason);
						continue;
					}
					if (!setPaths.Add(target.Path.ToString()))
					{
						information.Add(VoiceSettingsMessages.ChangedTwice(name));
						continue;
					}
					problem = CheckOnItsOwn(original, target, change.Value, name, out object? value);
					if (problem is not null)
					{
						information.Add(problem);
						continue;
					}
					string setSummary = $"Change the {name} from {SettingValueDisplay.Of(target.CurrentValue)} to {SettingValueDisplay.Of(value)}.";
					prepared.Add(new PreparedSet(target.Path, value,
						SettingChangeRowText.ForSet(change, setSummary, target, value)));
					break;

				case SettingOperation.Remove:
					if (target.Kind != SettingTargetKind.ListItem)
					{
						information.Add(VoiceSettingsMessages.RemoveNeedsItem(name));
						continue;
					}
					if (!removePaths.Add(target.Path.ToString()))
					{
						information.Add(VoiceSettingsMessages.ChangedTwice(name));
						continue;
					}
					prepared.Add(new PreparedRemove(WithoutLastIndex(target.Path), target.Index!.Value,
						SettingChangeRowText.ForRemove(change, $"Remove {name}.", target)));
					break;

				case SettingOperation.Add:
					if (target.Kind != SettingTargetKind.List)
					{
						information.Add(VoiceSettingsMessages.AddNeedsList(name));
						continue;
					}
					var add = PrepareAdd(original, target, change, out problem);
					if (add is null)
					{
						information.Add(problem!);
						continue;
					}
					prepared.Add(add);
					break;
			}
		}

		return prepared;
	}

	private PreparedAdd? PrepareAdd(Settings original, SettingTarget list, ProposedSettingChange change, out string? problem)
	{
		Type itemType = list.Descriptor.ItemType!;
		string itemKind = SettingDisplayName.ItemKind(list.Descriptor);
		problem = null;

		if (change.Value is not JObject details || itemType.GetConstructor(Type.EmptyTypes) is null)
		{
			problem = VoiceSettingsMessages.AddNeedsDetails(itemKind);
			return null;
		}

		// A blank item stands in for the new one, so options that depend on the item itself
		// (a prompt's reasoning levels) have something to read. Pass 2 checks again on the
		// real item.
		object blank = Activator.CreateInstance(itemType)!;
		var fields = new List<(SettingDescriptor Field, object? Value)>();
		var seen = new HashSet<string>(StringComparer.Ordinal);

		foreach (var property in details.Properties())
		{
			var field = SettingDescriptor.Find(itemType, property.Name);
			if (field is null || (!field.IsDenied && (!field.IsValue || !field.IsWritable)))
			{
				problem = VoiceSettingsMessages.AddUnknownField(itemKind, property.Name);
				return null;
			}
			if (field.IsDenied)
			{
				problem = VoiceSettingsMessages.AddRefused(itemKind, field.Denied!.Reason);
				return null;
			}
			if (!seen.Add(field.Name))
				continue;

			var fieldTarget = new SettingTarget(SettingTargetKind.Value, list.Path.Append(field.Name),
				blank, field, null, blank, list.Descriptor);
			string fieldName = $"{SettingDisplayName.Words(field.Name)} for the new {itemKind}";
			problem = CheckOnItsOwn(original, fieldTarget, property.Value, fieldName, out object? value);
			if (problem is not null)
			{
				problem = VoiceSettingsMessages.AddRefused(itemKind, problem);
				return null;
			}

			field.Property.SetValue(blank, Copy(value));
			fields.Add((field, value));
		}

		if (blank is SpeechToTextServiceSettings speechService && speechService.Provider == SpeechToTextProviders.None)
		{
			// The live refresh cannot build a service with no provider and fails until the
			// next start (issue #483). A None the model asked for is refused; a provider it
			// left out starts as OpenAi, as the Speech page's Add button does, and the row
			// says so.
			if (seen.Contains(nameof(SpeechToTextServiceSettings.Provider)))
			{
				problem = VoiceSettingsMessages.AddRefused(itemKind, VoiceSettingsMessages.SpeechServiceNeedsProvider);
				return null;
			}

			var providerField = SettingDescriptor.Find(itemType, nameof(SpeechToTextServiceSettings.Provider))!;
			speechService.Provider = SpeechToTextProviders.OpenAi;
			fields.Add((providerField, SpeechToTextProviders.OpenAi));
		}

		var nameField = SettingDescriptor.NameOf(itemType);
		string? itemName = nameField?.Property.GetValue(blank) as string;
		if (nameField?.ItemName is { Required: true } && string.IsNullOrWhiteSpace(itemName))
		{
			problem = VoiceSettingsMessages.AddNeedsName(itemKind);
			return null;
		}

		string? givenName = string.IsNullOrWhiteSpace(itemName) || !seen.Contains(nameField!.Name) ? null : itemName.Trim();
		string summary = givenName is null
			? $"Add a new {itemKind}."
			: $"Add a new {itemKind} called \"{givenName}\".";
		var row = SettingChangeRowText.ForAdd(change, summary, list, itemKind, givenName, fields);
		return new PreparedAdd(list.Path, itemType, itemKind, fields, row);
	}

	/// <summary>
	/// The checks that need only the change and the current settings. Answers the reason it
	/// fails, or null with the value converted to the setting's type.
	/// </summary>
	private string? CheckOnItsOwn(Settings original, SettingTarget target, JToken? token, string name, out object? value)
	{
		var descriptor = target.Descriptor;
		var conversion = SettingValueConverter.Convert(descriptor, token, name);
		value = conversion.Value;
		if (!conversion.Succeeded)
			return conversion.Problem;

		string shown = SettingValueConverter.Show(token);

		if (IsTempDirectory(descriptor))
		{
			// The Settings dialog runs this check before every save. Without it a blank or
			// relative folder would be stored and used at once, and recordings would land
			// beside the program, or fail, until the next start repaired it (issue #230).
			var folder = TempDirectorySetting.Normalize(value as string);
			if (folder.WasRepaired)
				return VoiceSettingsMessages.TempDirectoryRefused(folder.Problem!);
			value = folder.Path;
			return null;
		}

		if (descriptor.Kind == SettingKind.Hotkey)
		{
			string trimmed = (value as string ?? string.Empty).Trim();
			if (trimmed.Length == 0)
			{
				bool allowEmpty = SettingDisplayName.CoreHotkeyFor(target)?.AllowEmpty ?? true;
				if (!allowEmpty)
					return VoiceSettingsMessages.CannotBeEmpty(name);
				value = descriptor.CanBeEmpty ? null : string.Empty;
				return null;
			}

			bool registers = descriptor.Hotkey!.Registers;
			string? error = HotkeyValidator.Validate(trimmed, allowSendKeysSyntax: !registers);
			if (error is not null)
				return VoiceSettingsMessages.HotkeyInvalid(name, shown, error);

			// The spelling the Hotkeys page writes, so the file reads the same either way.
			value = registers ? Hotkey.Canonicalize(trimmed) : trimmed;
			return null;
		}

		if (descriptor.ItemName is { Required: true } && value is string required && string.IsNullOrWhiteSpace(required))
			return VoiceSettingsMessages.CannotBeEmpty(name);

		if (descriptor.Range is { } range && value is not null && SettingDescriptor.IsNumber(value.GetType()))
		{
			double number = System.Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
			if (number < range.Minimum || number > range.Maximum)
				return VoiceSettingsMessages.OutOfRange(name, range.Minimum, range.Maximum, shown);
		}

		if (value is null)
			return null;

		switch (descriptor.ChoiceSource)
		{
			case VoiceChoiceSource.PlaybackSpeeds:
				double speed = System.Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
				if (!PlaybackSpeedOptions.Speeds.Any(s => Math.Abs(s - speed) < 1e-9))
					return VoiceSettingsMessages.NotAnOption(name, shown, SettingChoices.For(target, original, _live)!);
				return null;

			case VoiceChoiceSource.DictationInsertOptions:
			case VoiceChoiceSource.Microphones:
			case VoiceChoiceSource.Voices:
				var options = SettingChoices.For(target, original, _live)!;
				string? match = MatchOption(options, (string)value);
				if (match is null)
					return VoiceSettingsMessages.NotAnOption(name, shown, options);
				value = match;
				return null;

			case VoiceChoiceSource.SpeechServiceNames:
			case VoiceChoiceSource.ModelNames:
				// Spelled as configured where it matches one. A name the same set adds is
				// left as given and checked in pass 2, once the new item is in.
				value = MatchOption(SettingChoices.For(target, original, _live)!, (string)value) ?? value;
				return null;
		}

		return null;
	}

	// ---- Pass 2 -------------------------------------------------------------------------

	/// <summary>The checks that need the other changes in the set. Answers the reason it fails, or null.</summary>
	private string? CheckInContext(Settings candidate, SettingTarget target)
	{
		var descriptor = target.Descriptor;
		object? value = target.CurrentValue;
		string name = SettingDisplayName.Of(target);

		switch (descriptor.ChoiceSource)
		{
			case VoiceChoiceSource.SpeechServiceNames when value is string service:
			{
				var options = SettingChoices.For(target, candidate, _live)!;
				if (!options.Contains(service, StringComparer.Ordinal))
					return VoiceSettingsMessages.NotAnOption(name, $"\"{service}\"", options);
				break;
			}
			case VoiceChoiceSource.ModelNames when value is string model:
			{
				var options = SettingChoices.For(target, candidate, _live)!;
				if (!options.Contains(model, LlmModelIndex.NameComparer))
					return VoiceSettingsMessages.NotAnOption(name, $"\"{model}\"", options);
				break;
			}
			case VoiceChoiceSource.PromptReasoningLevels when value is not null:
			{
				var model = SettingChoices.ModelOf(target.Owner, candidate);
				if (model is null)
					break;
				var options = SettingChoices.For(target, candidate, _live)!;
				if (options.Count == 0)
					return VoiceSettingsMessages.NoReasoningLevels(name, model.Name);
				if (!options.Contains(value.ToString()!, StringComparer.Ordinal))
					return VoiceSettingsMessages.NotAnOption(name, $"\"{value}\"", options);
				break;
			}
		}

		if (descriptor.Kind == SettingKind.Hotkey)
		{
			string? other = VoiceHotkeyClash.FindClash(candidate, target);
			if (other is not null)
				return VoiceSettingsMessages.HotkeyClash(name, SettingValueDisplay.Of(value), other);
		}

		if (target.Owner is LlmModelConfig llmModel)
			return CheckAnthropicTemperature(llmModel, descriptor, name);

		return null;
	}

	/// <summary>
	/// Anthropic refuses a temperature above 1, though the setting's range allows 2 for
	/// OpenAI (issue #483). Checked on the model as the whole set leaves it, so a change of
	/// provider that brings an existing high temperature to Anthropic is caught too. When the
	/// same set writes both, both are refused and the model is left as it is.
	/// </summary>
	private static string? CheckAnthropicTemperature(LlmModelConfig model, SettingDescriptor descriptor, string name)
	{
		if (model.Provider != LlmProvider.Anthropic
			|| model.CustomTemperature is not decimal temperature
			|| temperature <= LlmModelConfig.AnthropicMaximumTemperature)
			return null;

		double maximum = (double)LlmModelConfig.AnthropicMaximumTemperature;
		string shown = VoiceSettingsMessages.Number((double)temperature);

		if (descriptor.Name == nameof(LlmModelConfig.CustomTemperature))
			return VoiceSettingsMessages.AnthropicTemperatureTooHigh(name, shown, maximum);
		if (descriptor.Name == nameof(LlmModelConfig.Provider))
			return VoiceSettingsMessages.AnthropicProviderTemperatureTooHigh(name, shown, maximum);
		return null;
	}

	/// <summary>
	/// A copy of <paramref name="original"/> with every change in <paramref name="changes"/>
	/// made, and for each change the settings it wrote, found on the copy.
	/// </summary>
	private static Settings Build(
		Settings original,
		IReadOnlyList<PreparedChange> changes,
		out Dictionary<PreparedChange, List<SettingTarget>> written)
	{
		var candidate = SettingsWorkingCopy.Clone(original);
		written = changes.ToDictionary(c => c, _ => new List<SettingTarget>());

		foreach (var set in changes.OfType<PreparedSet>())
		{
			var target = SettingLocator.Find(candidate, set.Path).Target!;
			target.SetValue(Copy(set.Value));
			written[set].Add(target);
		}

		var removes = changes.OfType<PreparedRemove>()
			.OrderBy(r => r.ListPath.ToString(), StringComparer.Ordinal)
			.ThenByDescending(r => r.Index);
		foreach (var remove in removes)
		{
			var list = SettingLocator.Find(candidate, remove.ListPath).Target!;
			RemoveAt(list, remove.Index);
		}

		foreach (var add in changes.OfType<PreparedAdd>())
		{
			var list = SettingLocator.Find(candidate, add.ListPath).Target!;
			object item = Activator.CreateInstance(add.ItemType)!;
			foreach (var (field, value) in add.Fields)
				field.Property.SetValue(item, Copy(value));

			int index = Append(list, item);
			var itemPath = WithIndex(add.ListPath, index);
			foreach (var (field, _) in add.Fields)
			{
				var target = SettingLocator.Find(candidate, itemPath.Append(field.Name)).Target;
				if (target is not null)
					written[add].Add(target);
			}
		}

		// A new prompt starts with Id 0; give it the next free one, as a load would.
		PromptIdBackfill.Apply(candidate.LlmSettings?.Prompts);

		return candidate;
	}

	private static void RemoveAt(SettingTarget list, int index)
	{
		object? value = list.Descriptor.Property.GetValue(list.Owner);
		if (value is Array array)
		{
			var shorter = Array.CreateInstance(array.GetType().GetElementType()!, array.Length - 1);
			for (int from = 0, to = 0; from < array.Length; from++)
			{
				if (from != index)
					shorter.SetValue(array.GetValue(from), to++);
			}
			list.Descriptor.Property.SetValue(list.Owner, shorter);
			return;
		}

		((IList)value!).RemoveAt(index);
	}

	private static int Append(SettingTarget list, object item)
	{
		object? value = list.Descriptor.Property.GetValue(list.Owner);
		Type itemType = list.Descriptor.ItemType!;

		if (list.Descriptor.IsArray)
		{
			var old = value as Array ?? Array.CreateInstance(itemType, 0);
			var longer = Array.CreateInstance(itemType, old.Length + 1);
			Array.Copy(old, longer, old.Length);
			longer.SetValue(item, old.Length);
			list.Descriptor.Property.SetValue(list.Owner, longer);
			return old.Length;
		}

		if (value is not IList existing)
		{
			existing = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(itemType))!;
			list.Descriptor.Property.SetValue(list.Owner, existing);
		}

		existing.Add(item);
		return existing.Count - 1;
	}

	/// <summary>A list value is copied, so no two settings objects ever share one list.</summary>
	private static object? Copy(object? value)
	{
		if (value is IList list && value is not Array && value.GetType().IsGenericType)
		{
			var copy = (IList)Activator.CreateInstance(value.GetType())!;
			foreach (var item in list)
				copy.Add(item);
			return copy;
		}
		return value;
	}

	private static bool IsTempDirectory(SettingDescriptor descriptor) =>
		descriptor.Property.DeclaringType == typeof(SpeechToTextSettings)
		&& descriptor.Name == nameof(SpeechToTextSettings.TempDirectory);

	private static string? MatchOption(IReadOnlyList<string> options, string value)
	{
		string trimmed = value.Trim();
		return options.FirstOrDefault(o => string.Equals(o, trimmed, StringComparison.Ordinal))
			?? options.FirstOrDefault(o => string.Equals(o, trimmed, StringComparison.OrdinalIgnoreCase));
	}

	private static SettingPath WithoutLastIndex(SettingPath path) => WithIndex(path, null);

	private static SettingPath WithIndex(SettingPath path, int? index)
	{
		var segments = path.Segments.ToList();
		segments[^1] = segments[^1] with { Index = index };
		return SettingPath.From(segments);
	}

	// ---- Prepared changes ---------------------------------------------------------------

	private abstract class PreparedChange
	{
		protected PreparedChange(AcceptedSettingChange row)
		{
			Row = row;
		}

		/// <summary>The change as the confirmation window shows it, with the proposal it came from.</summary>
		public AcceptedSettingChange Row { get; }
	}

	private sealed class PreparedSet : PreparedChange
	{
		public PreparedSet(SettingPath path, object? value, AcceptedSettingChange row)
			: base(row)
		{
			Path = path;
			Value = value;
		}

		public SettingPath Path { get; }

		public object? Value { get; }
	}

	private sealed class PreparedRemove : PreparedChange
	{
		public PreparedRemove(SettingPath listPath, int index, AcceptedSettingChange row)
			: base(row)
		{
			ListPath = listPath;
			Index = index;
		}

		public SettingPath ListPath { get; }

		public int Index { get; }
	}

	private sealed class PreparedAdd : PreparedChange
	{
		public PreparedAdd(
			SettingPath listPath,
			Type itemType,
			string itemKind,
			IReadOnlyList<(SettingDescriptor Field, object? Value)> fields,
			AcceptedSettingChange row)
			: base(row)
		{
			ListPath = listPath;
			ItemType = itemType;
			ItemKind = itemKind;
			Fields = fields;
		}

		public SettingPath ListPath { get; }

		public Type ItemType { get; }

		public string ItemKind { get; }

		public IReadOnlyList<(SettingDescriptor Field, object? Value)> Fields { get; }
	}
}
