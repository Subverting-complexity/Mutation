using System;
using System.IO;
using System.Linq;
using CognitiveSupport;
using Mutation.Ui.Services;
using Mutation.Ui.Views.SettingsUi;
using Newtonsoft.Json;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>The outcome of applying or undoing a voice settings change.</summary>
/// <param name="Problem">Why nothing changed, in plain English. Null when it succeeded.</param>
internal sealed record VoiceSettingsOutcome(bool Succeeded, string? Problem)
{
	public static VoiceSettingsOutcome Done { get; } = new(true, null);

	public static VoiceSettingsOutcome Failed(string problem) => new(false, problem);

	/// <summary>
	/// Nothing was applied because the settings changed after the voice command was checked
	/// (issue #490). Marked, so the confirmation window can offer only Close without reading
	/// the message text.
	/// </summary>
	public static VoiceSettingsOutcome Stale() => Failed(VoiceSettingsMessages.StaleReview) with { IsStale = true };

	/// <summary>True when the settings changed after the voice command was checked. Applying again cannot work.</summary>
	public bool IsStale { get; init; }
}

/// <summary>
/// Puts accepted voice changes into the live settings, and takes the last one back out
/// (issue #476).
/// <para>
/// Apply backs up <c>Mutation.json</c> first and applies nothing if the backup cannot be
/// written. It then commits, saves and calls the live-apply step exactly as a save from the
/// Settings dialog does, so the change takes effect at once. Undo restores the newest backup
/// the same way, then deletes it, so a second undo goes back one change further.
/// </para>
/// </summary>
internal sealed class VoiceSettingsApplier
{
	private static readonly JsonSerializerSettings Serializer = new()
	{
		Converters = { new Newtonsoft.Json.Converters.StringEnumConverter() },
	};

	private readonly Settings _live;
	private readonly ISettingsManager _settingsManager;
	private readonly VoiceSettingsChangeReviewer _reviewer;
	private readonly SettingsBackupStore _backups;
	private readonly Action? _onLiveApply;

	/// <param name="onLiveApply">
	/// What the Settings dialog calls after a save, so every part of the app picks up the new
	/// settings without a restart (issue #475).
	/// </param>
	public VoiceSettingsApplier(
		Settings live,
		ISettingsManager settingsManager,
		VoiceSettingsChangeReviewer reviewer,
		SettingsBackupStore backups,
		Action? onLiveApply)
	{
		_live = live ?? throw new ArgumentNullException(nameof(live));
		_settingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));
		_reviewer = reviewer ?? throw new ArgumentNullException(nameof(reviewer));
		_backups = backups ?? throw new ArgumentNullException(nameof(backups));
		_onLiveApply = onLiveApply;
	}

	public VoiceSettingsOutcome Apply(SettingsChangeReview review)
	{
		ArgumentNullException.ThrowIfNull(review);

		if (review.Accepted.Count == 0)
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.NothingToApply);

		// The user may take a while to confirm, and the settings can change meanwhile. The
		// accepted changes are checked again against the settings as they are now, and the
		// copy built from that check is what is committed, so nothing saved in between is
		// overwritten with an older value.
		var proposals = review.Accepted.Select(a => a.Proposal).ToList();
		var current = _reviewer.Review(_live, new ProposedChangeSet(proposals, Array.Empty<string>()));
		if (current.Accepted.Count != proposals.Count || current.Information.Count > 0)
			return VoiceSettingsOutcome.Stale();

		var backup = _backups.TryCreate();
		if (!backup.Succeeded)
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.BackupFailed(backup.Problem ?? "unknown error"));

		if (!TryCommitAndSave(current.Candidate, out string? problem))
		{
			// The backup holds what is still in force, so undoing to it would do nothing.
			_backups.TryDelete(backup.FilePath!);
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.SaveFailed(problem!));
		}

		RunLiveApply();
		return VoiceSettingsOutcome.Done;
	}

	public VoiceSettingsOutcome Undo()
	{
		string? newest = _backups.Newest();
		if (newest is null)
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.NothingToUndo);

		Settings restored;
		try
		{
			string json = File.ReadAllText(newest);
			restored = JsonConvert.DeserializeObject<Settings>(json, Serializer)
				?? throw new JsonSerializationException("The backup file is empty.");
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.UndoFailed(ex.Message));
		}

		if (!TryCommitAndSave(restored, out string? problem))
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.UndoFailed(problem!));

		_backups.TryDelete(newest);
		RunLiveApply();
		return VoiceSettingsOutcome.Done;
	}

	/// <summary>
	/// Commits <paramref name="settings"/> into the live settings and saves them. If the save
	/// fails, the live settings are put back as they were, so the app does not run on values
	/// the file does not hold.
	/// </summary>
	private bool TryCommitAndSave(Settings settings, out string? problem)
	{
		var before = SettingsWorkingCopy.Clone(_live);
		try
		{
			SettingsWorkingCopy.CommitInto(_live, settings);
			_settingsManager.SaveSettingsToFile(_live);
			problem = null;
			return true;
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("Applying a voice settings change", ex);
			try
			{
				SettingsWorkingCopy.CommitInto(_live, before);
			}
			catch (Exception restoreEx)
			{
				ErrorLogger.LogError("Restoring the settings after a failed voice settings change", restoreEx);
			}
			problem = ex.Message;
			return false;
		}
	}

	private void RunLiveApply()
	{
		try
		{
			_onLiveApply?.Invoke();
		}
		catch (Exception ex)
		{
			// Saved already, so the change holds from the next start even if a part of the
			// app could not pick it up now.
			ErrorLogger.LogError("Applying voice settings changes live", ex);
		}
	}
}
