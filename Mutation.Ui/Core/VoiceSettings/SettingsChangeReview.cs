using System.Collections.Generic;
using CognitiveSupport;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// One change that passed every check, described for the confirmation window (issues #476
/// and #477).
/// </summary>
/// <param name="Proposal">The change as the AI model proposed it. Applying checks it again.</param>
/// <param name="Summary">One sentence, for example "Change the rate from 8 to 5."</param>
/// <param name="Label">A short name for the row, for example "Rate" or "New prompt "Shorten"".</param>
/// <param name="Path">The setting path, for example <c>TextToSpeechSettings.Rate</c>.</param>
/// <param name="CurrentValue">
/// The value now, as the left value box shows it. "New item" for an added list item.
/// </param>
/// <param name="NewValue">
/// The value after the change, as the right value box shows it. "Item removed" for a removed
/// list item.
/// </param>
/// <param name="Section">
/// The Settings window page the setting is on, for example "Text to Speech" (issue #490).
/// Empty only for a change built by hand, as some tests do.
/// </param>
internal sealed record AcceptedSettingChange(
	ProposedSettingChange Proposal,
	string Summary,
	string Label,
	string Path,
	string CurrentValue,
	string NewValue,
	string Section = "");

/// <summary>
/// The result of checking a set of proposed changes (issue #476): the changes that may be
/// applied, and an information-only line for each part that will not be, with a reason.
/// </summary>
/// <param name="Candidate">
/// A copy of the settings with every accepted change made. The live settings are not touched
/// until the changes are applied.
/// </param>
internal sealed record SettingsChangeReview(
	IReadOnlyList<AcceptedSettingChange> Accepted,
	IReadOnlyList<string> Information,
	Settings Candidate);
