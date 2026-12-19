using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>The outcome of writing one backup.</summary>
internal sealed record SettingsBackupResult(bool Succeeded, string? FilePath, string? Problem);

/// <summary>
/// The dated copies of <c>Mutation.json</c> that a voice settings change leaves behind, in a
/// <c>Backups</c> folder next to the settings file (issue #476). Each copy has the date and
/// time in its name, and only the newest <see cref="KeepCount"/> are kept.
/// <para>
/// This is separate from <c>Mutation.json.bak</c>, which every save replaces and which this
/// class never touches. That file only ever holds the state before the last save of any
/// kind, so one later save from the Settings dialog would leave nothing to undo.
/// </para>
/// </summary>
internal sealed class SettingsBackupStore
{
	public const int KeepCount = 10;
	public const string FolderName = "Backups";

	// Sorts the same way as text and as time, so the newest file is the last name.
	private const string StampFormat = "yyyy-MM-dd_HH-mm-ss-fff";

	private readonly string _settingsFilePath;
	private readonly string _stem;
	private readonly string _extension;
	private readonly TimeProvider _clock;

	public SettingsBackupStore(string settingsFilePath, TimeProvider clock)
	{
		if (string.IsNullOrWhiteSpace(settingsFilePath))
			throw new ArgumentException("A settings file path is needed.", nameof(settingsFilePath));

		_settingsFilePath = Path.GetFullPath(settingsFilePath);
		_stem = Path.GetFileNameWithoutExtension(_settingsFilePath);
		_extension = Path.GetExtension(_settingsFilePath);
		_clock = clock ?? throw new ArgumentNullException(nameof(clock));
		BackupDirectory = Path.Combine(Path.GetDirectoryName(_settingsFilePath) ?? string.Empty, FolderName);
	}

	public string BackupDirectory { get; }

	/// <summary>
	/// Copies the settings file into the backup folder, creating the folder if it is not
	/// there, then deletes all but the newest <see cref="KeepCount"/> copies. Never throws for
	/// a file system fault: the caller applies nothing when this does not succeed.
	/// </summary>
	public SettingsBackupResult TryCreate()
	{
		if (!File.Exists(_settingsFilePath))
			return new SettingsBackupResult(false, null, VoiceSettingsMessages.NoSettingsFile);

		string target;
		try
		{
			Directory.CreateDirectory(BackupDirectory);

			DateTime stamp = _clock.GetLocalNow().DateTime;
			string? newest = List().FirstOrDefault();
			if (newest is not null && TryReadStamp(newest, out DateTime newestStamp) && newestStamp >= stamp)
			{
				// The clock went back, or two backups landed in one millisecond. A later
				// copy must still sort as the newest, or undo would restore the wrong one.
				stamp = newestStamp.AddMilliseconds(1);
			}

			target = PathFor(stamp);
			while (File.Exists(target))
			{
				stamp = stamp.AddMilliseconds(1);
				target = PathFor(stamp);
			}

			File.Copy(_settingsFilePath, target, overwrite: false);
		}
		catch (Exception ex) when (IsFileSystemFault(ex))
		{
			return new SettingsBackupResult(false, null, ex.Message.TrimEnd('.'));
		}

		Prune();
		return new SettingsBackupResult(true, target, null);
	}

	/// <summary>Every backup, newest first. Files in the folder with other names are ignored.</summary>
	public IReadOnlyList<string> List()
	{
		if (!Directory.Exists(BackupDirectory))
			return Array.Empty<string>();

		try
		{
			return Directory.EnumerateFiles(BackupDirectory, $"{_stem}-*{_extension}")
				.Select(path => (Path: path, Ok: TryReadStamp(path, out DateTime stamp), Stamp: stamp))
				.Where(entry => entry.Ok)
				.OrderByDescending(entry => entry.Stamp)
				.Select(entry => entry.Path)
				.ToList();
		}
		catch (Exception ex) when (IsFileSystemFault(ex))
		{
			return Array.Empty<string>();
		}
	}

	/// <summary>The newest backup, or null when there is none.</summary>
	public string? Newest() => List().FirstOrDefault();

	/// <summary>Deletes one backup. A file that cannot be deleted is left where it is.</summary>
	public void TryDelete(string backupPath)
	{
		try
		{
			File.Delete(backupPath);
		}
		catch (Exception ex) when (IsFileSystemFault(ex))
		{
			CognitiveSupport.ErrorLogger.LogError("Deleting a voice settings backup", ex);
		}
	}

	private void Prune()
	{
		foreach (string old in List().Skip(KeepCount))
			TryDelete(old);
	}

	private string PathFor(DateTime stamp) =>
		Path.Combine(BackupDirectory, $"{_stem}-{stamp.ToString(StampFormat, CultureInfo.InvariantCulture)}{_extension}");

	private bool TryReadStamp(string path, out DateTime stamp)
	{
		stamp = default;
		string name = Path.GetFileNameWithoutExtension(path);
		string prefix = _stem + "-";
		if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			return false;

		return DateTime.TryParseExact(name[prefix.Length..], StampFormat, CultureInfo.InvariantCulture,
			DateTimeStyles.None, out stamp);
	}

	private static bool IsFileSystemFault(Exception ex) =>
		ex is IOException or UnauthorizedAccessException or SecurityException or NotSupportedException or ArgumentException;
}
