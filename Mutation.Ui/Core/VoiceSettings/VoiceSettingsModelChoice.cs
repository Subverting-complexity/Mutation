using System;
using System.Collections.Generic;
using System.Linq;
using CognitiveSupport;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Which AI model the voice settings command uses, and what the <b>Voice settings command model</b>
/// drop-down on the AI page offers (issue #478).
/// <para>
/// The saved choice is kept as a name. A model can be renamed or deleted after it was chosen,
/// and the command must still run, so a name that is no longer configured falls back to the
/// app's default model, the same one a prompt with no model of its own uses.
/// </para>
/// </summary>
internal static class VoiceSettingsModelChoice
{
	/// <summary>The model name to send the request to.</summary>
	public static string Resolve(LlmSettings? llm)
	{
		string? chosen = llm?.SettingsCommandModelName?.Trim();
		if (string.IsNullOrEmpty(chosen))
			return LlmSettings.DefaultModel;

		bool configured = llm!.Models?.Any(m => string.Equals(m.Name?.Trim(), chosen, StringComparison.Ordinal)) ?? false;
		return configured ? chosen : LlmSettings.DefaultModel;
	}

	/// <summary>
	/// The names the drop-down lists: every configured model, once each, in the order the AI
	/// page lists them, with the default model first when it is not configured, as the prompt
	/// editor does.
	/// </summary>
	public static IReadOnlyList<string> Options(LlmSettings? llm)
	{
		var names = new List<string>();
		foreach (var model in llm?.Models ?? new List<LlmModelConfig>())
		{
			string name = model.Name?.Trim() ?? string.Empty;
			if (name.Length > 0 && !names.Contains(name, StringComparer.Ordinal))
				names.Add(name);
		}

		if (!names.Contains(LlmSettings.DefaultModel, StringComparer.Ordinal))
			names.Insert(0, LlmSettings.DefaultModel);

		return names;
	}
}
