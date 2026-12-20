using System;
using System.Collections.Generic;
using System.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>One accepted change as a row of the confirmation window, with its tick box.</summary>
internal sealed class VoiceChangeRow
{
	public VoiceChangeRow(AcceptedSettingChange change)
	{
		Change = change ?? throw new ArgumentNullException(nameof(change));
	}

	public AcceptedSettingChange Change { get; }

	/// <summary>Ticked by default: the user unticks a change they do not want.</summary>
	public bool IsTicked { get; set; } = true;
}

/// <summary>
/// What the confirmation window shows for one spoken instruction (issue #477): the
/// instruction, a row with a tick box for each change that may be applied, and an
/// information row for each part that will not be.
/// </summary>
internal sealed class VoiceChangeConfirmation
{
	public VoiceChangeConfirmation(string instruction, SettingsChangeReview review)
	{
		Review = review ?? throw new ArgumentNullException(nameof(review));
		Instruction = instruction ?? string.Empty;
		Changes = review.Accepted.Select(a => new VoiceChangeRow(a)).ToList();
	}

	/// <summary>What the user said, as transcribed.</summary>
	public string Instruction { get; }

	public SettingsChangeReview Review { get; }

	public IReadOnlyList<VoiceChangeRow> Changes { get; }

	public IReadOnlyList<string> Information => Review.Information;

	/// <summary>
	/// False when no change passed the checks. The window then offers only Close, because
	/// Apply changes and Reject would both do nothing.
	/// </summary>
	public bool HasChangesToApply => Changes.Count > 0;

	public bool AllTicked => Changes.All(r => r.IsTicked);

	public IReadOnlyList<AcceptedSettingChange> Ticked() =>
		Changes.Where(r => r.IsTicked).Select(r => r.Change).ToList();
}
