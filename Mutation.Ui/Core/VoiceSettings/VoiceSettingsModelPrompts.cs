using System.Collections.Generic;
using CognitiveSupport;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// The messages the voice settings command sends to the AI model (issue #478).
/// <list type="number">
/// <item>The spoken instruction and the path catalogue, without values. The model answers
/// with the paths it needs.</item>
/// <item>The instruction and the current values of those paths, with their options and
/// ranges. The model answers with the proposed changes, in the shape
/// <see cref="ProposedChangeSetReader"/> reads.</item>
/// </list>
/// The settings text comes only from <see cref="VoiceSettingsPromptJson"/>, which never
/// reads a denied value, so no API key can reach the model from here.
/// </summary>
internal static class VoiceSettingsModelPrompts
{
	public const string ChoosePathsInstructions =
		"You help a person change the settings of Mutation, a Windows app for dictation, AI prompts, "
		+ "screen text recognition and reading text aloud, by speaking to it. "
		+ "You receive their spoken instruction, transcribed, and a catalogue of every setting path you may use. "
		+ "The catalogue has no values. "
		+ "Choose every path you need to carry out the instruction: each setting to change, each list to add an item to "
		+ "or remove an item from, and each setting whose current value you must read to decide, such as the current "
		+ "rate when asked to make it faster. "
		+ "Use each path exactly as the catalogue writes it. "
		+ "Reply with only a JSON object, with no other text and no code fence, in this shape: "
		+ "{\"paths\": [\"Section.Setting\", \"Section.List\"], \"unresolved\": [\"...\"]}. "
		+ "In \"unresolved\", write one short, plain sentence to the person for each part of the instruction that no path covers, "
		+ "saying it was not changed. "
		+ "API keys, service addresses, window positions and values Mutation manages itself are not in the catalogue "
		+ "and can never be changed by voice. "
		+ "If nothing in the instruction is about settings, reply with an empty \"paths\" list and say so in \"unresolved\".";

	public const string ProposeChangesInstructions =
		"You help a person change the settings of Mutation, a Windows app, by speaking to it. "
		+ "You receive their spoken instruction, transcribed, and the current value of each setting you asked for. "
		+ "A setting can list its \"options\", a \"minimum\" and \"maximum\", whether it \"canBeEmpty\", and whether it is set "
		+ "\"onlyWhenAdding\" an item. A list shows its \"items\" by index and the \"newItemFields\" a new item has. "
		+ "Propose the changes that carry out the instruction, and nothing else. "
		+ "Reply with only a JSON object, with no other text and no code fence, in this shape: "
		+ "{\"changes\": ["
		+ "{\"operation\": \"set\", \"path\": \"Section.Setting\", \"value\": 5}, "
		+ "{\"operation\": \"add\", \"path\": \"Section.List\", \"value\": {\"Field\": \"value\"}}, "
		+ "{\"operation\": \"remove\", \"path\": \"Section.List[2]\"}"
		+ "], \"unresolved\": [\"...\"]}. "
		+ "Rules: "
		+ "Use a value from \"options\" when a setting has them, spelled exactly as listed. "
		+ "Keep a number between its minimum and maximum. "
		+ "For a relative request, such as faster, louder or a bit shorter, choose a sensible new value from the current value and the range. "
		+ "To add an item, give the fields the person asked for and every required field; the others keep their starting values. "
		+ "To remove an item, use the list path with the item's index from \"items\". "
		+ "Change a setting at most once. "
		+ "When part of the instruction is unclear, impossible, or needs a setting listed as unavailable, do not guess: "
		+ "write one short, plain sentence to the person about it in \"unresolved\", saying it was not changed.";

	/// <summary>Said when a reply was not one JSON object, before asking once more.</summary>
	public const string NotJsonReminder =
		"That reply was not a valid JSON object. Reply again with only the JSON object, in the shape you were given, and nothing else.";

	public static IList<LlmChatMessage> ChoosePaths(string instruction, JObject catalogue) => new List<LlmChatMessage>
	{
		new(LlmChatRole.System, ChoosePathsInstructions),
		new(LlmChatRole.User, Serialize(new JObject
		{
			["instruction"] = instruction,
			["catalogue"] = catalogue,
		})),
	};

	public static IList<LlmChatMessage> ProposeChanges(string instruction, JObject currentValues) => new List<LlmChatMessage>
	{
		new(LlmChatRole.System, ProposeChangesInstructions),
		new(LlmChatRole.User, Serialize(new JObject
		{
			["instruction"] = instruction,
			["current"] = currentValues,
		})),
	};

	// Not indented: the catalogue is long, and the model reads it as well either way.
	private static string Serialize(JObject value) => value.ToString(Formatting.None);
}
