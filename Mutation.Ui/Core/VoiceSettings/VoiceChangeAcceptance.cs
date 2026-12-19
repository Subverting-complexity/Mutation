using System;
using System.Linq;
using CognitiveSupport;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Applies the rows the user left ticked in the confirmation window, and only those
/// (issue #477).
/// <para>
/// Unticking a row can break a change the user kept. For example, a new AI model and a
/// prompt moved to it are two rows: with the model unticked, the prompt would point at a model
/// that does not exist. So when some rows are unticked, the ticked ones are checked again on
/// their own before anything is applied. If they no longer pass, nothing is applied and the
/// user is told which change needs which, and can tick it again or untick the rest.
/// </para>
/// <para>
/// Without this check the applier would still refuse the set, because it checks again too,
/// but it would say the settings had changed since the command, which is not what happened.
/// </para>
/// </summary>
internal sealed class VoiceChangeAcceptance
{
	private readonly Settings _live;
	private readonly VoiceSettingsChangeReviewer _reviewer;
	private readonly VoiceSettingsApplier _applier;

	public VoiceChangeAcceptance(Settings live, VoiceSettingsChangeReviewer reviewer, VoiceSettingsApplier applier)
	{
		_live = live ?? throw new ArgumentNullException(nameof(live));
		_reviewer = reviewer ?? throw new ArgumentNullException(nameof(reviewer));
		_applier = applier ?? throw new ArgumentNullException(nameof(applier));
	}

	public VoiceSettingsOutcome Accept(VoiceChangeConfirmation confirmation)
	{
		ArgumentNullException.ThrowIfNull(confirmation);

		var ticked = confirmation.Ticked();
		if (ticked.Count == 0)
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.NothingTicked);

		if (confirmation.AllTicked)
			return _applier.Apply(confirmation.Review);

		var proposals = ticked.Select(t => t.Proposal).ToList();
		var narrowed = _reviewer.Review(_live, new ProposedChangeSet(proposals, Array.Empty<string>()));
		if (narrowed.Accepted.Count != proposals.Count || narrowed.Information.Count > 0)
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.TickedNeedUnticked(narrowed.Information));

		return _applier.Apply(narrowed);
	}
}
