using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Reads the AI model's structured reply into a <see cref="ProposedChangeSet"/> (issue #476).
/// The reply has this shape:
/// <code>
/// {
///   "changes": [
///     { "operation": "set", "path": "TextToSpeechSettings.Rate", "value": 5 },
///     { "operation": "add", "path": "LlmSettings.Prompts", "value": { "Name": "Summarise" } },
///     { "operation": "remove", "path": "HotKeyRouterSettings.Mappings[2]" }
///   ],
///   "unresolved": [ "You asked for the AirPods microphone, but no match was found." ]
/// }
/// </code>
/// A change the reader cannot make sense of, such as an unknown operation, becomes an
/// unresolved line rather than failing the whole reply, so the rest can still be checked.
/// </summary>
internal static class ProposedChangeSetReader
{
	public const string UnreadableReply = "The reply to your request could not be read, so nothing was changed.";

	public static ProposedChangeSet Read(string? json)
	{
		JObject root;
		try
		{
			root = JObject.Parse(json ?? string.Empty);
		}
		catch (JsonReaderException)
		{
			return new ProposedChangeSet(Array.Empty<ProposedSettingChange>(), new[] { UnreadableReply });
		}

		var changes = new List<ProposedSettingChange>();
		var unresolved = new List<string>();

		if (root["changes"] is JArray changeArray)
		{
			foreach (var token in changeArray)
			{
				if (token is not JObject change)
				{
					unresolved.Add(VoiceSettingsMessages.UnresolvedFallback);
					continue;
				}

				string? operationText = change["operation"]?.Type == JTokenType.String ? change.Value<string>("operation") : null;
				string? path = change["path"]?.Type == JTokenType.String ? change.Value<string>("path") : null;

				if (!TryParseOperation(operationText, out var operation) || string.IsNullOrWhiteSpace(path))
				{
					unresolved.Add(VoiceSettingsMessages.UnresolvedFallback);
					continue;
				}

				// A missing "value" is not the same as "value": null, which clears a setting.
				JToken? value = change.TryGetValue("value", out var given) ? given : null;
				if (operation == SettingOperation.Set && value is null)
				{
					unresolved.Add(VoiceSettingsMessages.UnresolvedFallback);
					continue;
				}

				changes.Add(new ProposedSettingChange(operation, path!, value));
			}
		}

		if (root["unresolved"] is JArray unresolvedArray)
		{
			foreach (var token in unresolvedArray)
			{
				string? reason = token.Type == JTokenType.String
					? token.Value<string>()
					: (token as JObject)?.Value<string>("reason");
				unresolved.Add(string.IsNullOrWhiteSpace(reason) ? VoiceSettingsMessages.UnresolvedFallback : reason!.Trim());
			}
		}

		return new ProposedChangeSet(changes, unresolved);
	}

	private static bool TryParseOperation(string? text, out SettingOperation operation)
	{
		switch (text?.Trim().ToLowerInvariant())
		{
			case "set":
				operation = SettingOperation.Set;
				return true;
			case "add":
				operation = SettingOperation.Add;
				return true;
			case "remove":
				operation = SettingOperation.Remove;
				return true;
			default:
				operation = default;
				return false;
		}
	}
}
