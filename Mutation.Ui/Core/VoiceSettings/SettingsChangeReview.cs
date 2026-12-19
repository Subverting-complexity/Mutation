using System.Collections.Generic;
using CognitiveSupport;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// One change that passed every check, described for the confirmation window (issue #476).
/// </summary>
/// <param name="Proposal">The change as the AI model proposed it. Applying checks it again.</param>
/// <param name="Summary">One sentence, for example "Change the rate from 8 to 5."</param>
internal sealed record AcceptedSettingChange(ProposedSettingChange Proposal, string Summary);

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
