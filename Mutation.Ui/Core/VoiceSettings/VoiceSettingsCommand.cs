using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CognitiveSupport;
using Newtonsoft.Json.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// What the voice settings command worked out from one instruction: either what the
/// confirmation window shows, or why nothing can be shown.
/// </summary>
/// <param name="Confirmation">The changes and information rows. Null on a failure.</param>
/// <param name="Failure">Why the command failed, in plain English. Null when it worked.</param>
internal sealed record VoiceSettingsCommandResult(VoiceChangeConfirmation? Confirmation, string? Failure)
{
	public static VoiceSettingsCommandResult Failed(string failure) => new(null, failure);

	public static VoiceSettingsCommandResult Show(VoiceChangeConfirmation confirmation) => new(confirmation, null);
}

/// <summary>
/// Turns a transcribed instruction into the changes the confirmation window shows (issue
/// #478). It makes two calls to the AI model:
/// <list type="number">
/// <item>The instruction and the path catalogue, without values. The model names the paths
/// it needs.</item>
/// <item>The instruction and those paths' current values, options and ranges. The model
/// proposes the changes as JSON.</item>
/// </list>
/// A reply that is not a JSON object is asked for once more, then reported as a failure. The
/// proposed changes then go through <see cref="VoiceSettingsChangeReviewer"/>, which refuses
/// anything not allowed. Nothing here changes a setting: that waits for the user to accept.
/// </summary>
internal sealed class VoiceSettingsCommand
{
	private readonly ILlmService _llm;
	private readonly VoiceSettingsChangeReviewer _reviewer;
	private readonly ILiveSettingChoices _live;

	public VoiceSettingsCommand(ILlmService llm, VoiceSettingsChangeReviewer reviewer, ILiveSettingChoices live)
	{
		_llm = llm ?? throw new ArgumentNullException(nameof(llm));
		_reviewer = reviewer ?? throw new ArgumentNullException(nameof(reviewer));
		_live = live ?? throw new ArgumentNullException(nameof(live));
	}

	/// <summary>
	/// Works out the changes for <paramref name="instruction"/> against <paramref name="settings"/>.
	/// A model or network failure comes back as a failure result. Only a cancel through
	/// <paramref name="cancellationToken"/> throws.
	/// </summary>
	public async Task<VoiceSettingsCommandResult> WorkOutAsync(
		string? instruction,
		Settings settings,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(settings);

		string spoken = instruction?.Trim() ?? string.Empty;
		if (spoken.Length == 0)
			return VoiceSettingsCommandResult.Failed(VoiceSettingsMessages.NoInstruction);

		string model = VoiceSettingsModelChoice.Resolve(settings.LlmSettings);

		try
		{
			JObject? pathsReply = await AskForJsonAsync(
				VoiceSettingsModelPrompts.ChoosePaths(spoken, VoiceSettingsPromptJson.Catalogue(settings)),
				model,
				cancellationToken);
			if (pathsReply is null)
				return VoiceSettingsCommandResult.Failed(VoiceSettingsMessages.ReplyNotJson);

			var unresolved = ReadUnresolved(pathsReply);
			var paths = ReadPaths(pathsReply);
			if (paths.Count == 0)
			{
				// Nothing to look up, so there is nothing to propose. The window still opens,
				// with only the reasons, so the user hears what was not understood.
				if (unresolved.Count == 0)
					unresolved.Add(VoiceSettingsMessages.NothingMatched);
				return Confirmation(spoken, settings, new ProposedChangeSet(Array.Empty<ProposedSettingChange>(), unresolved));
			}

			JObject? changesReply = await AskForJsonAsync(
				VoiceSettingsModelPrompts.ProposeChanges(spoken, VoiceSettingsPromptJson.CurrentValues(settings, paths, _live)),
				model,
				cancellationToken);
			if (changesReply is null)
				return VoiceSettingsCommandResult.Failed(VoiceSettingsMessages.ReplyNotJson);

			var proposed = ProposedChangeSetReader.Read(changesReply.ToString());
			var allUnresolved = unresolved.Concat(proposed.Unresolved).Distinct(StringComparer.Ordinal).ToList();
			if (proposed.Changes.Count == 0 && allUnresolved.Count == 0)
				allUnresolved.Add(VoiceSettingsMessages.NothingMatched);

			return Confirmation(spoken, settings, new ProposedChangeSet(proposed.Changes, allUnresolved));
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("Voice settings command", ex);
			return VoiceSettingsCommandResult.Failed(VoiceSettingsMessages.ModelFailed(LlmFailureMessages.Describe(ex)));
		}
	}

	private VoiceSettingsCommandResult Confirmation(string spoken, Settings settings, ProposedChangeSet proposed) =>
		VoiceSettingsCommandResult.Show(new VoiceChangeConfirmation(spoken, _reviewer.Review(settings, proposed)));

	/// <summary>
	/// Sends <paramref name="messages"/>, and once more with a reminder when the reply is not
	/// a JSON object. Null when the second reply is not one either.
	/// </summary>
	private async Task<JObject?> AskForJsonAsync(IList<LlmChatMessage> messages, string model, CancellationToken cancellationToken)
	{
		var options = new LlmRequestOptions { EntryPoint = LlmEntryPoint.VoiceSettingsCommand };

		string reply = await _llm.CreateChatCompletion(messages, model, options, cancellationToken);
		if (ModelReplyJson.TryParseObject(reply, out JObject parsed))
			return parsed;

		var retry = new List<LlmChatMessage>(messages)
		{
			new(LlmChatRole.Assistant, reply ?? string.Empty),
			new(LlmChatRole.User, VoiceSettingsModelPrompts.NotJsonReminder),
		};
		reply = await _llm.CreateChatCompletion(retry, model, options, cancellationToken);
		return ModelReplyJson.TryParseObject(reply, out parsed) ? parsed : null;
	}

	private static List<string> ReadPaths(JObject reply)
	{
		var paths = new List<string>();
		if (reply["paths"] is not JArray array)
			return paths;

		foreach (var token in array)
		{
			if (token.Type != JTokenType.String)
				continue;
			string path = token.Value<string>()!.Trim();
			if (path.Length > 0 && !paths.Contains(path, StringComparer.Ordinal))
				paths.Add(path);
		}

		return paths;
	}

	private static List<string> ReadUnresolved(JObject reply)
	{
		var reasons = new List<string>();
		if (reply["unresolved"] is not JArray array)
			return reasons;

		foreach (var token in array)
		{
			string? reason = token.Type == JTokenType.String ? token.Value<string>() : null;
			if (!string.IsNullOrWhiteSpace(reason))
				reasons.Add(reason.Trim());
		}

		return reasons;
	}
}
