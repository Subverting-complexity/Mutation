using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CognitiveSupport;
using CognitiveSupport.VoiceSettings;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// The current options for a setting with a fixed set of choices (issue #476): an enum's
/// names, the configured speech services or models, the playback speeds, the dictation
/// insert options, or a list only the running app knows.
/// </summary>
internal static class SettingChoices
{
	/// <summary>
	/// The options, or null when the setting takes any value of its type. An empty list
	/// means the setting has a fixed set of choices and none are available right now.
	/// </summary>
	public static IReadOnlyList<string>? For(SettingTarget target, Settings settings, ILiveSettingChoices live)
	{
		var descriptor = target.Descriptor;

		if (descriptor.ChoiceSource is VoiceChoiceSource source)
		{
			return source switch
			{
				VoiceChoiceSource.SpeechServiceNames => Names(settings.SpeechToTextSettings?.Services?.Select(s => s?.Name)),
				VoiceChoiceSource.ModelNames => Names(settings.LlmSettings?.Models?.Select(m => m?.Name)),
				VoiceChoiceSource.PlaybackSpeeds => PlaybackSpeedOptions.Speeds
					.Select(speed => speed.ToString(CultureInfo.InvariantCulture)).ToList(),
				VoiceChoiceSource.DictationInsertOptions => Enum.GetNames<DictationInsertOption>(),
				VoiceChoiceSource.Microphones => Names(live.GetMicrophones()),
				VoiceChoiceSource.Voices => Names(live.GetInstalledVoices()),
				VoiceChoiceSource.PromptReasoningLevels => PromptReasoningLevels(target.Owner, settings, descriptor),
				_ => Array.Empty<string>(),
			};
		}

		if (descriptor.Kind == SettingKind.ChoiceList && descriptor.ItemType is { IsEnum: true } itemType)
			return Enum.GetNames(itemType);

		if (descriptor.ValueType.IsEnum)
			return Enum.GetNames(descriptor.ValueType);

		return null;
	}

	/// <summary>
	/// The model a prompt runs on, or null when it names none or a model that is not
	/// configured.
	/// </summary>
	public static LlmModelConfig? ModelOf(object owner, Settings settings)
	{
		if (owner is not LlmSettings.LlmPrompt prompt || string.IsNullOrWhiteSpace(prompt.ModelName))
			return null;
		return settings.LlmSettings?.Models?.FirstOrDefault(m =>
			m is not null && LlmModelIndex.NameComparer.Equals(m.Name, prompt.ModelName));
	}

	private static IReadOnlyList<string> PromptReasoningLevels(object owner, Settings settings, SettingDescriptor descriptor)
	{
		var model = ModelOf(owner, settings);

		// No known model: the resolver picks what is sent, so every level is a fair choice.
		if (model is null)
			return Enum.GetNames(descriptor.ValueType);

		return ReasoningLevelCatalog.InServiceOrder(model.Provider, model.ReasoningLevels)
			.Select(level => level.ToString())
			.ToList();
	}

	private static IReadOnlyList<string> Names(IEnumerable<string?>? names) =>
		names is null
			? Array.Empty<string>()
			: names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!).Distinct(StringComparer.Ordinal).ToList();
}
