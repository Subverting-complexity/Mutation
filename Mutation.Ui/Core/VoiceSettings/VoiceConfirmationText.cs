using System;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Every label in the voice settings confirmation window, and the names a screen reader
/// reads for its rows and boxes (issue #477). Kept out of the window so it can be tested
/// without a screen.
/// </summary>
internal static class VoiceConfirmationText
{
	public const string WindowTitle = "Voice settings changes";

	public const string Heading = "If you accept, the following changes will be applied";

	public const string InstructionLabel = "You said";

	public const string CurrentValueLabel = "Current value";

	public const string NewValueLabel = "New value";

	public const string NotChangedLabel = "Not changed";

	public const string ReasonLabel = "Reason";

	public const string Accept = "Accept";

	public const string Reject = "Reject";

	public const string Close = "Close";

	public const string Ticked = "Ticked";

	public const string NotTicked = "Not ticked";

	/// <summary>
	/// The longest value the row's spoken name carries. A prompt's instructions can run to
	/// pages; read out in full each time focus enters the row, they would bury the label and
	/// the other value. The whole text is always in the value box.
	/// </summary>
	public const int MaxSpokenValueLength = 200;

	public const string SpokenValueCut = "and more, shown in full in the box";

	/// <summary>
	/// What a screen reader says as focus enters a change row, for example "Rate. Current
	/// value: 8. New value: 5. Ticked."
	/// </summary>
	public static string RowName(AcceptedSettingChange change, bool ticked)
	{
		ArgumentNullException.ThrowIfNull(change);
		return $"{change.Label}. {CurrentValueLabel}: {Spoken(change.CurrentValue)}. "
			+ $"{NewValueLabel}: {Spoken(change.NewValue)}. {(ticked ? Ticked : NotTicked)}.";
	}

	/// <summary>What a screen reader says as focus enters an information row.</summary>
	public static string InformationName(string reason) => $"{NotChangedLabel}. {reason}";

	/// <summary>The tick box's own name, read with its state when the box itself has focus.</summary>
	public static string TickBoxName(AcceptedSettingChange change) => $"Apply {change.Label}";

	public static string CurrentBoxName(AcceptedSettingChange change) => $"{CurrentValueLabel} of {change.Label}";

	public static string NewBoxName(AcceptedSettingChange change) => $"{NewValueLabel} of {change.Label}";

	/// <summary>
	/// A value as it is read inside a row's name: on one line, and cut at
	/// <see cref="MaxSpokenValueLength"/> characters with a note that the rest is in the box.
	/// </summary>
	public static string Spoken(string value)
	{
		string oneLine = string.Join(" ", (value ?? string.Empty).Split(
			new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
		if (oneLine.Length <= MaxSpokenValueLength)
			return oneLine;
		return $"{oneLine[..MaxSpokenValueLength].TrimEnd()}, {SpokenValueCut}";
	}
}
