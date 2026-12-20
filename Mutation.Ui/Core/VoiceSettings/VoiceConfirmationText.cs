using System;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Every label in the voice settings confirmation window, and the names a screen reader
/// reads for its rows and boxes (issues #477 and #490). Kept out of the window so it can be
/// tested without a screen.
/// </summary>
internal static class VoiceConfirmationText
{
	public const string WindowTitle = "Voice settings changes";

	/// <summary>The heading over the change rows, shown when there is something to apply.</summary>
	public const string ChangesHeading = "If you choose Apply changes, the ticked changes below are made";

	/// <summary>The heading over the rows for parts of the request that will not be applied.</summary>
	public const string NotChangedHeading = "These parts were not changed";

	/// <summary>
	/// The heading when no part of the request can be applied. Close also reads it as its
	/// description, because Close is then the only button and has focus.
	/// </summary>
	public const string NothingCanChangeHeading = "Nothing in your request can be changed";

	public const string InstructionLabel = "You said";

	public const string CurrentValueLabel = "Current value";

	public const string NewValueLabel = "New value";

	public const string NotChangedLabel = "Not changed";

	public const string ReasonLabel = "Reason";

	public const string Apply = "Apply changes";

	public const string Reject = "Reject";

	public const string Close = "Close";

	public const string PressTabToReview = "Press Tab to review.";

	/// <summary>
	/// The longest value the row's spoken name carries. A prompt's instructions can run to
	/// pages; read out in full each time focus enters the row, they would bury the label and
	/// the other value. The whole text is always in the value box.
	/// </summary>
	public const int MaxSpokenValueLength = 200;

	public const string SpokenValueCut = "and more, shown in full in the box";

	/// <summary>
	/// The row's label with its Settings page, for example "Timeout seconds (AI assistance)",
	/// so two settings with the same name on different pages never sound the same. Shown as
	/// the tick box's text and used in every name the row's controls are read with.
	/// </summary>
	public static string RowLabel(AcceptedSettingChange change)
	{
		ArgumentNullException.ThrowIfNull(change);
		return string.IsNullOrWhiteSpace(change.Section) ? change.Label : $"{change.Label} ({change.Section})";
	}

	/// <summary>
	/// Where to find the setting in the Settings window, for example "Text to Speech, Rate".
	/// Shown under the tick box in place of the setting's path in the settings file.
	/// </summary>
	public static string LocationLine(AcceptedSettingChange change)
	{
		ArgumentNullException.ThrowIfNull(change);
		return string.IsNullOrWhiteSpace(change.Section) ? change.Label : $"{change.Section}, {change.Label}";
	}

	/// <summary>
	/// What a screen reader says as focus enters a change row, for example "Rate (Text to
	/// Speech). Current value: 8. New value: 5." Whether the row is ticked is left to the
	/// tick box, which says its own state, so it is not said twice and the name never goes
	/// stale when the tick changes.
	/// </summary>
	public static string RowName(AcceptedSettingChange change)
	{
		ArgumentNullException.ThrowIfNull(change);
		return $"{RowLabel(change)}. {CurrentValueLabel}: {Spoken(change.CurrentValue)}. "
			+ $"{NewValueLabel}: {Spoken(change.NewValue)}.";
	}

	/// <summary>
	/// What a screen reader says as focus enters an information row. Only "Not changed": the
	/// reason is read once, from the Reason box, rather than twice in a row.
	/// </summary>
	public const string InformationName = NotChangedLabel;

	/// <summary>The tick box's own name, read with its state when the box itself has focus.</summary>
	public static string TickBoxName(AcceptedSettingChange change) => $"Apply {RowLabel(change)}";

	public static string CurrentBoxName(AcceptedSettingChange change) => $"{CurrentValueLabel} of {RowLabel(change)}";

	public static string NewBoxName(AcceptedSettingChange change) => $"{NewValueLabel} of {RowLabel(change)}";

	/// <summary>
	/// What <b>Apply changes</b> says after its name, so a user who presses Enter at once knows
	/// what it will do, for example "Applies 3 ticked changes. 1 part was not changed. Press
	/// Tab to review." The middle sentence is left out when every part can be applied.
	/// </summary>
	public static string ApplyDescription(int tickedCount, int notChangedCount)
	{
		string first = tickedCount <= 0
			? "No changes are ticked, so nothing will be changed."
			: tickedCount == 1
				? "Applies 1 ticked change."
				: $"Applies {tickedCount} ticked changes.";
		string middle = notChangedCount <= 0
			? string.Empty
			: notChangedCount == 1
				? " 1 part was not changed."
				: $" {notChangedCount} parts were not changed.";
		return $"{first}{middle} {PressTabToReview}";
	}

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
