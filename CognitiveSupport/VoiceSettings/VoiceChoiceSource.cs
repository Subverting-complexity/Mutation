namespace CognitiveSupport.VoiceSettings;

/// <summary>
/// Where the options for a setting with a fixed set of choices come from, for a setting
/// whose type alone does not say. An enum setting needs no mark: its options are its names.
/// </summary>
public enum VoiceChoiceSource
{
	/// <summary>The names of the configured speech services.</summary>
	SpeechServiceNames = 1,

	/// <summary>The names of the configured AI models.</summary>
	ModelNames = 2,

	/// <summary>The playback speeds in <see cref="PlaybackSpeedOptions.Speeds"/>.</summary>
	PlaybackSpeeds = 3,

	/// <summary>The dictation insert options the Interface page offers.</summary>
	DictationInsertOptions = 4,

	/// <summary>The microphones Windows reports, in their on-screen order. Only the running app knows them.</summary>
	Microphones = 5,

	/// <summary>The installed text-to-speech voices. Only the running app knows them.</summary>
	Voices = 6,

	/// <summary>The reasoning levels ticked for the model of the prompt that holds this setting.</summary>
	PromptReasoningLevels = 7,
}
