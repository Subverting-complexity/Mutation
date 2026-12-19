using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>What one proposed change does.</summary>
internal enum SettingOperation
{
	/// <summary>Sets one value.</summary>
	Set,

	/// <summary>Adds an item at the end of a list.</summary>
	Add,

	/// <summary>Removes one list item.</summary>
	Remove,
}

/// <summary>
/// One change the AI model proposed (issue #476). <see cref="Path"/> is the text the model
/// sent, unparsed, so a malformed path can still be named in the reason it is refused.
/// </summary>
/// <param name="Value">The new value for a set, or the new item's named values for an add. Unused for a remove.</param>
internal sealed record ProposedSettingChange(SettingOperation Operation, string Path, JToken? Value = null);

/// <summary>
/// Everything the AI model returned for one spoken instruction: the changes it proposes, and
/// a plain-English reason for each part of the instruction it could not match, such as
/// "You asked for the AirPods microphone, but no match was found".
/// </summary>
internal sealed record ProposedChangeSet(
	IReadOnlyList<ProposedSettingChange> Changes,
	IReadOnlyList<string> Unresolved);
