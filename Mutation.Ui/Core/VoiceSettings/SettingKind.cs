namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>What sort of value a setting holds, as the voice settings command sees it (issue #476).</summary>
internal enum SettingKind
{
	/// <summary>Free text.</summary>
	Text,

	/// <summary>A whole or decimal number, usually with a range.</summary>
	Number,

	/// <summary>On or off.</summary>
	YesNo,

	/// <summary>One of a fixed set of options.</summary>
	Choice,

	/// <summary>A keyboard shortcut.</summary>
	Hotkey,

	/// <summary>A list of options, each from a fixed set, set as a whole.</summary>
	ChoiceList,

	/// <summary>A list of items that can be added to or removed from.</summary>
	List,

	/// <summary>A group of settings, such as <c>TextToSpeechSettings</c>.</summary>
	Section,

	/// <summary>A value the voice command cannot read or write, such as a window position. Every one is denied.</summary>
	Unsupported,
}
