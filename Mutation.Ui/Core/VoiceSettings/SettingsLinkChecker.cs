using System;
using System.Collections.Generic;
using System.Linq;
using CognitiveSupport;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>One setting that points at another by name, and no longer finds it.</summary>
/// <param name="Key">Identifies the link, so the same break before and after a change counts once.</param>
/// <param name="Description">The end of a sentence, for example "the active speech service "Deepgram" would no longer exist".</param>
internal sealed record BrokenSettingLink(string Key, string Description);

/// <summary>
/// Finds settings that point at something missing (issue #476): the active speech service,
/// a model a prompt uses, an empty list of models or speech services, and two models or two
/// services with one name. A voice change is refused as a whole when it adds such a break,
/// unless the same change set also points the link somewhere valid.
/// </summary>
internal static class SettingsLinkChecker
{
	public static IReadOnlyList<BrokenSettingLink> Find(Settings settings)
	{
		var broken = new List<BrokenSettingLink>();

		var services = settings.SpeechToTextSettings?.Services ?? Array.Empty<SpeechToTextServiceSettings>();
		if (services.Length == 0)
			broken.Add(new("no-services", VoiceSettingsMessages.NoSpeechServices));

		// Ordinal, as the main window and the Speech page match the active service.
		foreach (var duplicate in Duplicates(services.Select(s => s?.Name), StringComparer.Ordinal))
			broken.Add(new($"service-name:{duplicate}", VoiceSettingsMessages.DuplicateServiceName(duplicate)));

		string? active = settings.SpeechToTextSettings?.ActiveSpeechToTextService;
		if (!string.IsNullOrWhiteSpace(active)
			&& !services.Any(s => string.Equals(s?.Name, active, StringComparison.Ordinal)))
			broken.Add(new("active-service", VoiceSettingsMessages.ActiveServiceMissing(active)));

		var models = settings.LlmSettings?.Models ?? new List<LlmModelConfig>();
		if (models.Count == 0)
			broken.Add(new("no-models", VoiceSettingsMessages.NoModels));

		foreach (var duplicate in Duplicates(models.Select(m => m?.Name), LlmModelIndex.NameComparer))
			broken.Add(new($"model-name:{duplicate.ToLowerInvariant()}", VoiceSettingsMessages.DuplicateModelName(duplicate)));

		var modelNames = new HashSet<string>(
			models.Where(m => !string.IsNullOrWhiteSpace(m?.Name)).Select(m => m.Name),
			LlmModelIndex.NameComparer);

		foreach (var prompt in settings.LlmSettings?.Prompts ?? new List<LlmSettings.LlmPrompt>())
		{
			if (prompt is null || string.IsNullOrWhiteSpace(prompt.ModelName) || modelNames.Contains(prompt.ModelName))
				continue;
			broken.Add(new(
				$"prompt-model:{prompt.Id}:{prompt.ModelName.ToLowerInvariant()}",
				VoiceSettingsMessages.PromptModelMissing(prompt.Name, prompt.ModelName)));
		}

		return broken;
	}

	/// <summary>The breaks in <paramref name="after"/> that <paramref name="before"/> did not already have.</summary>
	public static IReadOnlyList<BrokenSettingLink> Introduced(Settings before, Settings after)
	{
		var existing = new HashSet<string>(Find(before).Select(b => b.Key), StringComparer.Ordinal);
		return Find(after).Where(b => !existing.Contains(b.Key)).ToList();
	}

	private static IEnumerable<string> Duplicates(IEnumerable<string?> names, StringComparer comparer)
	{
		var seen = new HashSet<string>(comparer);
		var reported = new HashSet<string>(comparer);
		foreach (var name in names)
		{
			if (string.IsNullOrWhiteSpace(name))
				continue;
			if (!seen.Add(name) && reported.Add(name))
				yield return name;
		}
	}
}
