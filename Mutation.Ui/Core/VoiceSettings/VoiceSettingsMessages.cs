using System.Collections.Generic;
using System.Globalization;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Every sentence the voice settings engine shows the user, in one place (issue #476). Each
/// says what was not done and why, in plain words, because the user hears it read out and
/// may not have the Settings dialog in front of them.
/// </summary>
internal static class VoiceSettingsMessages
{
	public const string UnresolvedFallback = "Part of your request could not be matched to a setting, so it was not changed.";

	public const string NothingToApply = "There were no changes to make.";

	public const string StaleReview =
		"Your settings changed after the voice command was checked, so nothing was changed. Try the command again.";

	public const string NothingToUndo = "There is no voice settings change to undo.";

	public const string NothingTicked = "No changes were ticked, so nothing was changed.";

	/// <summary>
	/// Said when the rows left ticked in the confirmation window do not work without a row the
	/// user unticked (issue #477). The reasons say which link would break.
	/// </summary>
	public static string TickedNeedUnticked(IReadOnlyList<string> reasons) =>
		reasons.Count == 0
			? "Nothing was changed, because the ticked changes do not work without the ones you unticked. Tick them again, or untick the changes that need them."
			: $"Nothing was changed, because the ticked changes do not work without the ones you unticked. {string.Join(" ", reasons)} Tick them again, or untick the changes that need them.";

	public const string NoSettingsFile = "there is no settings file to back up yet";

	public static string UnknownPath(string path) => $"There is no setting called {path}, so it was not changed.";

	public static string WrongType(string name, string expected, string value) =>
		$"The {name} needs {expected}, so {value} could not be used.";

	public static string CannotBeEmpty(string name) => $"The {name} cannot be left empty.";

	public static string OutOfRange(string name, double minimum, double maximum, string value) =>
		$"The {name} must be between {Number(minimum)} and {Number(maximum)}, so {value} could not be used.";

	public static string NotAnOption(string name, string value, IReadOnlyList<string> options) =>
		options.Count == 0
			? $"There are no options to choose from for the {name}, so {value} could not be used."
			: $"{value} is not one of the options for the {name}. The options are: {string.Join(", ", options)}.";

	public static string NoReasoningLevels(string name, string model) =>
		$"The AI model \"{model}\" does not use reasoning levels, so the {name} was not changed.";

	/// <summary>Said when a voice change gives an Anthropic model a temperature it refuses (issue #483).</summary>
	public static string AnthropicTemperatureTooHigh(string name, string value, double maximum) =>
		$"The {name} must be between 0 and {Number(maximum)} for an Anthropic model, so {value} could not be used.";

	/// <summary>Said when a voice change moves a model to Anthropic while its temperature is above what Anthropic accepts (issue #483).</summary>
	public static string AnthropicProviderTemperatureTooHigh(string name, string temperature, double maximum) =>
		$"The {name} cannot be Anthropic while its custom temperature is {temperature}, because Anthropic models accept a temperature between 0 and {Number(maximum)} only.";

	/// <summary>Said when a speech service is added by voice with the provider None (issue #483).</summary>
	public const string SpeechServiceNeedsProvider =
		"A speech service needs a provider Mutation can use: OpenAi, Deepgram or Microsoft.";

	public static string HotkeyInvalid(string name, string value, string error) =>
		$"{value} is not a shortcut Mutation can use for the {name}. {error}";

	public static string HotkeyClash(string name, string value, string other) =>
		$"The {name} cannot be {value}, because {other} already uses that shortcut.";

	public static string SetNeedsValue(string name) =>
		$"The {name} is a group of settings or a list, so it cannot be set to one value.";

	public static string AddNeedsList(string name) =>
		$"Items can only be added to a list, and the {name} is not a list.";

	public static string RemoveNeedsItem(string name) =>
		$"Only a list item can be removed, and the {name} is not one.";

	public static string ChangedTwice(string name) =>
		$"The {name} was changed more than once in one request, so only the first change was kept.";

	public static string AddNeedsDetails(string itemKind) =>
		$"A new {itemKind} needs its details as a set of named values, so it was not added.";

	public static string AddUnknownField(string itemKind, string field) =>
		$"A {itemKind} has no setting called {field}, so the new {itemKind} was not added.";

	public static string AddRefused(string itemKind, string reason) =>
		$"{reason} The new {itemKind} was not added.";

	public static string AddNeedsName(string itemKind) =>
		$"A new {itemKind} needs a name, so it was not added.";

	public static string BrokenLink(string description) =>
		$"None of the changes were made, because {description}.";

	public static string ActiveServiceMissing(string name) =>
		$"the active speech service \"{name}\" would no longer exist";

	public const string NoSpeechServices = "there would be no speech service left";

	public const string NoModels = "there would be no AI model left";

	public static string PromptModelMissing(string prompt, string model) =>
		$"the prompt \"{prompt}\" uses the AI model \"{model}\", which would no longer exist";

	public static string DuplicateModelName(string name) => $"two AI models would both be called \"{name}\"";

	public static string DuplicateServiceName(string name) => $"two speech services would both be called \"{name}\"";

	public static string BackupFailed(string reason) =>
		$"Nothing was changed, because the settings backup could not be written: {reason}.";

	public static string SaveFailed(string reason) =>
		$"Nothing was changed, because the settings could not be saved: {reason}";

	public static string UndoFailed(string reason) =>
		$"The last voice settings change could not be undone: {reason}";

	public static string RedoFailed(string reason) =>
		$"The last voice settings undo could not be redone: {reason}";

	public static string TempDirectoryRefused(string problem) =>
		$"{problem} The temp directory was not changed.";

	// The voice settings command itself (issue #478).

	/// <summary>The title of every status line the voice settings command shows.</summary>
	public const string StatusTitle = "Voice settings";

	public const string WorkingOut = "Working out the settings change you asked for...";

	/// <summary>
	/// Said when Retry is pressed on a recording made for the voice settings command (issue #486).
	/// It runs the command again, so the user is told their words will not be pasted.
	/// </summary>
	public const string RetryingCommand =
		"Transcribing the voice settings command again from the selected recording. Its words are not pasted.";

	public const string NoInstruction = "Nothing was heard in the recording, so nothing was changed.";

	public const string NothingMatched = "Nothing in your request matched a setting Mutation can change by voice, so nothing was changed.";

	public const string ReplyNotJson =
		"The AI model did not answer in a form Mutation could read, even when asked again, so nothing was changed. Try the command again.";

	public static string ModelFailed(string failure) =>
		$"The AI model could not work out the change: {failure}. Nothing was changed.";

	public const string Busy =
		"Mutation is still busy with a recording or with the last voice settings command, so this one did not start.";

	public const string DialogOpen =
		"A Mutation dialog, such as Settings, was opened while the change was worked out, so nothing was changed. Close the dialog, then give the voice settings command again.";

	// Feedback during and around the command (issue #491).

	/// <summary>Said when the user cancels the AI step with Escape or the shortcut.</summary>
	public const string Cancelled = "Cancelled. Nothing was changed.";

	/// <summary>
	/// Said when the shortcut is held while a Mutation dialog is open. Separate from
	/// <see cref="DialogOpen"/>, which is about a dialog opened while the change was worked out.
	/// </summary>
	public const string DialogOpenAtStart = "Close the dialog first, then try again.";

	/// <summary>Said when the confirmation window opened but could not come to the front.</summary>
	public const string ReadyBehind = "Your voice settings changes are ready. Switch to Mutation to review them.";

	public const string Applied =
		"Your settings were changed. To put them back, open the menu and choose Undo last voice settings change.";

	public const string Rejected = "You rejected the changes, so nothing was changed.";

	public const string ClosedWithNothingToApply = "Nothing was changed.";

	public const string UndoTitle = "Undo last voice settings change";

	/// <summary>
	/// The question asked before an undo. The backup is the whole settings file, so an undo
	/// also takes back every change made since, in the Settings window or by voice, keys
	/// included. The user must know that before they agree.
	/// </summary>
	public const string UndoQuestion =
		"This puts all of your settings back to how they were just before your last voice settings change. "
		+ "Any change you made after it is also undone, including changes made in the Settings window "
		+ "and changes to your API keys. Mutation saves your current settings first, so you can put them back "
		+ "with Redo last voice settings undo. Do you want to undo it?";

	public const string UndoConfirm = "Undo";

	public const string UndoCancel = "Cancel";

	public const string Undone = "Your settings are back to how they were before your last voice settings change.";

	public const string UndoCancelled = "Nothing was undone.";

	public const string RedoTitle = "Redo last voice settings undo";

	public const string NothingToRedo = "There is no voice settings undo to redo.";

	public const string Redone = "Your settings are back to how they were just before your last undo.";

	public static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
