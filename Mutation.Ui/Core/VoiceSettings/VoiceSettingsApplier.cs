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
/// <para>
/// Undo restores the whole settings file, so it would also lose every change made since. It
/// therefore saves the current settings first, into a separate <c>before-undo</c> set, and
/// undoes nothing if that copy cannot be written. Redo puts the newest of those back, after
/// saving the current settings as a normal undo backup, so Undo can take a redo back again.
/// A new applied change clears the redo set, because what it held is no longer "just before
/// the last undo" (issue #492).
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
	private readonly SettingsBackupStore _redoBackups;
	private readonly Action? _onLiveApply;

	/// <param name="backups">The copies an applied change leaves, which Undo restores.</param>
	/// <param name="redoBackups">
	/// The copies saved just before each undo, which Redo restores. Must be a different set
	/// from <paramref name="backups"/>, such as one made with <see cref="SettingsBackupStore.BeforeUndoKind"/>.
	/// </param>
	/// <param name="onLiveApply">
	/// What the Settings dialog calls after a save, so every part of the app picks up the new
	/// settings without a restart (issue #475).
	/// </param>
	public VoiceSettingsApplier(
		Settings live,
		ISettingsManager settingsManager,
		VoiceSettingsChangeReviewer reviewer,
		SettingsBackupStore backups,
		SettingsBackupStore redoBackups,
		Action? onLiveApply)
	{
		_live = live ?? throw new ArgumentNullException(nameof(live));
		_settingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));
		_reviewer = reviewer ?? throw new ArgumentNullException(nameof(reviewer));
		_backups = backups ?? throw new ArgumentNullException(nameof(backups));
		_redoBackups = redoBackups ?? throw new ArgumentNullException(nameof(redoBackups));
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

		// What Redo held came from before this change, so putting it back now would quietly
		// take this change away again.
		_redoBackups.ClearAll();
		RunLiveApply();
		return VoiceSettingsOutcome.Done;
	}

	public VoiceSettingsOutcome Undo()
	{
		string? newest = _backups.Newest();
		if (newest is null)
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.NothingToUndo);

		return RestoreFrom(newest, _backups, saveCurrentInto: _redoBackups, VoiceSettingsMessages.UndoFailed);
	}

	/// <summary>Puts back the settings from just before the last undo.</summary>
	public VoiceSettingsOutcome Redo()
	{
		string? newest = _redoBackups.Newest();
		if (newest is null)
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.NothingToRedo);

		return RestoreFrom(newest, _redoBackups, saveCurrentInto: _backups, VoiceSettingsMessages.RedoFailed);
	}

	/// <summary>
	/// Restores the backup at <paramref name="backupPath"/> and applies it at once. The current
	/// settings are copied into <paramref name="saveCurrentInto"/> first, and nothing is
	/// restored if that copy cannot be written, so a restore never loses the settings it
	/// replaces. On success the restored backup is deleted from <paramref name="source"/>, so
	/// the next restore goes one step further.
	/// </summary>
	private VoiceSettingsOutcome RestoreFrom(
		string backupPath,
		SettingsBackupStore source,
		SettingsBackupStore saveCurrentInto,
		Func<string, string> failed)
	{
		Settings restored;
		try
		{
			string json = File.ReadAllText(backupPath);
			restored = JsonConvert.DeserializeObject<Settings>(json, Serializer)
				?? throw new JsonSerializationException("The backup file is empty.");
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return VoiceSettingsOutcome.Failed(failed(ex.Message));
		}

		var safety = saveCurrentInto.TryCreate();
		if (!safety.Succeeded)
			return VoiceSettingsOutcome.Failed(VoiceSettingsMessages.BackupFailed(safety.Problem ?? "unknown error"));

		if (!TryCommitAndSave(restored, out string? problem))
		{
			// The copy holds what is still in force, so restoring it would do nothing.
			saveCurrentInto.TryDelete(safety.FilePath!);
			return VoiceSettingsOutcome.Failed(failed(problem!));
		}

		source.TryDelete(backupPath);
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
