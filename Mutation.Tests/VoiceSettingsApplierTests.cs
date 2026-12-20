using CognitiveSupport;
using Mutation.Ui.Core.VoiceSettings;
using Newtonsoft.Json.Linq;

namespace Mutation.Tests;

/// <summary>
/// Applying accepted voice changes and undoing them (issue #476): one dated backup per
/// applied set, only the newest ten kept, nothing applied when the backup cannot be written,
/// and undo putting the settings back exactly as they were. Undo saves the settings it
/// replaces first, and Redo puts them back (issue #492).
/// </summary>
public class VoiceSettingsApplierTests : IDisposable
{
	private readonly TempSettingsFile _file = new("voice-settings");
	private readonly FakeLiveSettingChoices _live = new();
	private readonly FixedWallClock _clock = new(new DateTimeOffset(2026, 12, 19, 15, 30, 0, TimeSpan.Zero));
	private readonly Settings _settings = VoiceSettingsTestData.Create();
	private readonly FakeVoiceSettingsManager _manager;
	private readonly SettingsBackupStore _backups;
	private readonly SettingsBackupStore _redoBackups;
	private int _liveApplies;

	public VoiceSettingsApplierTests()
	{
		_manager = new FakeVoiceSettingsManager(_file.FilePath);
		File.WriteAllText(_file.FilePath, VoiceSettingsTestData.Serialize(_settings));
		_backups = new SettingsBackupStore(_file.FilePath, _clock);
		_redoBackups = new SettingsBackupStore(_file.FilePath, _clock, SettingsBackupStore.BeforeUndoKind);
	}

	public void Dispose() => _file.Dispose();

	[Fact]
	public void Apply_ChangesTheLiveSettings_SavesThem_AndAppliesThemAtOnce()
	{
		var outcome = Applier().Apply(Review(Rate(5)));

		Assert.True(outcome.Succeeded);
		Assert.Equal(5, _settings.TextToSpeechSettings!.Rate);
		Assert.Equal(1, _manager.Saves);
		Assert.Equal(1, _liveApplies);
		Assert.Contains("\"Rate\": 5", File.ReadAllText(_file.FilePath));
	}

	[Fact]
	public void Apply_LeavesOneDatedBackup_HoldingTheSettingsFromBefore()
	{
		string before = File.ReadAllText(_file.FilePath);

		Applier().Apply(Review(Rate(5)));

		string backup = Assert.Single(Directory.GetFiles(_backups.BackupDirectory));
		Assert.Equal("Mutation-2026-12-19_15-30-00-000.json", Path.GetFileName(backup));
		Assert.Equal(before, File.ReadAllText(backup));
	}

	[Fact]
	public void Apply_KeepsOnlyTheNewestTenBackups()
	{
		var applier = Applier();
		for (int rate = -10; rate <= 1; rate++)
		{
			Assert.True(applier.Apply(Review(Rate(rate))).Succeeded);
			_clock.Advance(TimeSpan.FromMinutes(1));
		}

		var names = Directory.GetFiles(_backups.BackupDirectory).Select(Path.GetFileName).OrderBy(n => n).ToList();
		Assert.Equal(SettingsBackupStore.KeepCount, names.Count);
		Assert.Equal("Mutation-2026-12-19_15-32-00-000.json", names[0]);
		Assert.Equal("Mutation-2026-12-19_15-41-00-000.json", names[^1]);
	}

	[Fact]
	public void TwoBackupsInOneMillisecond_StillSortNewestLast()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(1)));
		applier.Apply(Review(Rate(2)));

		var newest = _backups.Newest()!;
		Assert.Equal("Mutation-2026-12-19_15-30-00-001.json", Path.GetFileName(newest));
		Assert.Contains("\"Rate\": 1", File.ReadAllText(newest));
	}

	[Fact]
	public void Apply_ChangesNothing_WhenTheBackupCannotBeWritten()
	{
		// A file where the folder should be: the folder cannot be created.
		File.WriteAllText(_backups.BackupDirectory, "in the way");
		string before = File.ReadAllText(_file.FilePath);

		var outcome = Applier().Apply(Review(Rate(5)));

		Assert.False(outcome.Succeeded);
		Assert.StartsWith("Nothing was changed, because the settings backup could not be written:", outcome.Problem);
		Assert.Equal(8, _settings.TextToSpeechSettings!.Rate);
		Assert.Equal(0, _manager.Saves);
		Assert.Equal(0, _liveApplies);
		Assert.Equal(before, File.ReadAllText(_file.FilePath));
	}

	[Fact]
	public void Apply_PutsTheLiveSettingsBack_WhenTheSaveFails()
	{
		_manager.FailNextSave = true;

		var outcome = Applier().Apply(Review(Rate(5)));

		Assert.False(outcome.Succeeded);
		Assert.Equal(8, _settings.TextToSpeechSettings!.Rate);
		Assert.Equal(0, _liveApplies);
		Assert.Empty(_backups.List());
	}

	[Fact]
	public void Apply_DoesNotTouchTheExistingBakFile()
	{
		string bak = _file.FilePath + ".bak";
		File.WriteAllText(bak, "previous save");

		Applier().Apply(Review(Rate(5)));
		Applier().Undo();

		Assert.Equal("previous save", File.ReadAllText(bak));
	}

	[Fact]
	public void Apply_RefusesAReviewMadeBeforeTheSettingsChanged()
	{
		var review = Review(new ProposedSettingChange(SettingOperation.Remove, "SpeechToTextSettings.Services[0]"));
		_settings.SpeechToTextSettings!.ActiveSpeechToTextService = "OpenAI Whisper";

		var outcome = Applier().Apply(review);

		Assert.False(outcome.Succeeded);
		Assert.Equal(VoiceSettingsMessages.StaleReview, outcome.Problem);
		Assert.True(outcome.IsStale);
		Assert.Equal(2, _settings.SpeechToTextSettings.Services!.Length);
	}

	// The confirmation window offers only Close after a stale apply, so no other failure may
	// be marked stale.
	[Fact]
	public void OnlyAStaleReview_IsMarkedStale()
	{
		Assert.False(VoiceSettingsOutcome.Failed(VoiceSettingsMessages.NothingToApply).IsStale);
		Assert.False(VoiceSettingsOutcome.Done.IsStale);
		Assert.True(VoiceSettingsOutcome.Stale().IsStale);
	}

	[Fact]
	public void Apply_KeepsAChangeMadeElsewhereSinceTheReview()
	{
		var review = Review(Rate(5));
		_settings.TextToSpeechSettings!.Volume = 42;

		Assert.True(Applier().Apply(review).Succeeded);

		Assert.Equal(5, _settings.TextToSpeechSettings.Rate);
		Assert.Equal(42, _settings.TextToSpeechSettings.Volume);
	}

	[Fact]
	public void Undo_RestoresTheSettingsExactlyAsTheyWere()
	{
		string before = VoiceSettingsTestData.Serialize(_settings);
		var applier = Applier();
		applier.Apply(Review(
			Rate(5),
			new ProposedSettingChange(SettingOperation.Remove, "LlmSettings.Prompts[0]"),
			new ProposedSettingChange(SettingOperation.Add, "IntervalTimers", new JObject { ["Name"] = "Water", ["IntervalMinutes"] = 45 }),
			new ProposedSettingChange(SettingOperation.Set, "SpeechToTextSettings.Services[1].ModelId", "nova-2")));

		var outcome = applier.Undo();

		Assert.True(outcome.Succeeded);
		Assert.Equal(before, VoiceSettingsTestData.Serialize(_settings));
		Assert.Equal(before, File.ReadAllText(_file.FilePath));
		Assert.Equal(2, _liveApplies);
		Assert.Empty(_backups.List());
	}

	[Fact]
	public void Undo_TwiceInARow_GoesBackOneChangeEachTime()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Apply(Review(Rate(6)));

		applier.Undo();
		Assert.Equal(5, _settings.TextToSpeechSettings!.Rate);

		applier.Undo();
		Assert.Equal(8, _settings.TextToSpeechSettings.Rate);
	}

	[Fact]
	public void Undo_WithNoBackup_SaysThereIsNothingToUndo()
	{
		var outcome = Applier().Undo();

		Assert.False(outcome.Succeeded);
		Assert.Equal(VoiceSettingsMessages.NothingToUndo, outcome.Problem);
		Assert.Equal(0, _liveApplies);
	}

	[Fact]
	public void Undo_LeavesOneBeforeUndoCopy_HoldingTheSettingsItReplaced()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		string beforeUndo = File.ReadAllText(_file.FilePath);

		Assert.True(applier.Undo().Succeeded);

		string copy = Assert.Single(Directory.GetFiles(_backups.BackupDirectory));
		Assert.Equal("Mutation-before-undo-2026-12-19_15-30-01-000.json", Path.GetFileName(copy));
		Assert.Equal(beforeUndo, File.ReadAllText(copy));
	}

	[Fact]
	public void TheUndoStore_IgnoresBeforeUndoCopies_AndTheRedoStoreIgnoresUndoBackups()
	{
		Directory.CreateDirectory(_backups.BackupDirectory);
		File.WriteAllText(Path.Combine(_backups.BackupDirectory, "Mutation-before-undo-2026-12-19_15-30-00-000.json"), "{}");
		File.WriteAllText(Path.Combine(_backups.BackupDirectory, "Mutation-2026-12-19_15-29-00-000.json"), "{}");

		Assert.Equal("Mutation-2026-12-19_15-29-00-000.json", Path.GetFileName(Assert.Single(_backups.List())));
		Assert.Equal("Mutation-before-undo-2026-12-19_15-30-00-000.json", Path.GetFileName(Assert.Single(_redoBackups.List())));
	}

	[Fact]
	public void Undo_TwiceInARow_StillGoesBackTwoVoiceChanges_WithTheBeforeUndoCopiesInTheSameFolder()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Apply(Review(Rate(6)));
		_clock.Advance(TimeSpan.FromSeconds(1));

		Assert.True(applier.Undo().Succeeded);
		Assert.Equal(5, _settings.TextToSpeechSettings!.Rate);
		Assert.True(applier.Undo().Succeeded);
		Assert.Equal(8, _settings.TextToSpeechSettings.Rate);

		Assert.Empty(_backups.List());
		Assert.Equal(2, _redoBackups.List().Count);
	}

	[Fact]
	public void Redo_PutsBackTheSettingsFromJustBeforeTheUndo_KeysIncluded()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		// A change made afterwards in the Settings window, which the undo also takes back.
		_settings.ApiKeys!.OpenAiApiKey = "sk-typed-in-later";
		_manager.SaveSettingsToFile(_settings);
		string beforeUndo = VoiceSettingsTestData.Serialize(_settings);

		applier.Undo();
		Assert.Equal(VoiceSettingsTestData.OpenAiKey, _settings.ApiKeys.OpenAiApiKey);

		var outcome = applier.Redo();

		Assert.True(outcome.Succeeded);
		Assert.Equal("sk-typed-in-later", _settings.ApiKeys.OpenAiApiKey);
		Assert.Equal(5, _settings.TextToSpeechSettings!.Rate);
		Assert.Equal(beforeUndo, VoiceSettingsTestData.Serialize(_settings));
		Assert.Equal(beforeUndo, File.ReadAllText(_file.FilePath));
		Assert.Equal(3, _liveApplies);
		Assert.Empty(_redoBackups.List());
	}

	[Fact]
	public void Redo_CanBeTakenBackByUndo()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Undo();
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Redo();
		Assert.Equal(5, _settings.TextToSpeechSettings!.Rate);

		_clock.Advance(TimeSpan.FromSeconds(1));
		Assert.True(applier.Undo().Succeeded);

		Assert.Equal(8, _settings.TextToSpeechSettings.Rate);
	}

	[Fact]
	public void Redo_AfterTwoUndos_GoesForwardOneStepAtATime()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Apply(Review(Rate(6)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Undo();
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Undo();
		_clock.Advance(TimeSpan.FromSeconds(1));

		Assert.True(applier.Redo().Succeeded);
		Assert.Equal(5, _settings.TextToSpeechSettings!.Rate);

		_clock.Advance(TimeSpan.FromSeconds(1));
		Assert.True(applier.Redo().Succeeded);
		Assert.Equal(6, _settings.TextToSpeechSettings.Rate);

		Assert.Equal(VoiceSettingsMessages.NothingToRedo, applier.Redo().Problem);
	}

	[Fact]
	public void ANewVoiceChange_ClearsWhatCanBeRedone()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Undo();
		Assert.Single(_redoBackups.List());

		_clock.Advance(TimeSpan.FromSeconds(1));
		Assert.True(applier.Apply(Review(Rate(2))).Succeeded);

		Assert.Empty(_redoBackups.List());
		Assert.Equal(VoiceSettingsMessages.NothingToRedo, applier.Redo().Problem);
		Assert.Equal(2, _settings.TextToSpeechSettings!.Rate);
	}

	[Fact]
	public void Redo_WithNothingUndone_SaysThereIsNothingToRedo()
	{
		var outcome = Applier().Redo();

		Assert.False(outcome.Succeeded);
		Assert.Equal(VoiceSettingsMessages.NothingToRedo, outcome.Problem);
		Assert.Equal(0, _liveApplies);
		Assert.Equal(0, _manager.Saves);
	}

	[Fact]
	public void Undo_UndoesNothing_WhenTheBeforeUndoCopyCannotBeWritten()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		// The settings file has gone, so there is nothing to copy before the undo.
		File.Delete(_file.FilePath);

		var outcome = applier.Undo();

		Assert.False(outcome.Succeeded);
		Assert.StartsWith("Nothing was changed, because the settings backup could not be written:", outcome.Problem);
		Assert.Equal(5, _settings.TextToSpeechSettings!.Rate);
		Assert.Single(_backups.List());
		Assert.Empty(_redoBackups.List());
		Assert.Equal(1, _liveApplies);
	}

	[Fact]
	public void Undo_RemovesTheBeforeUndoCopy_WhenTheSaveFails()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		_manager.FailNextSave = true;

		var outcome = applier.Undo();

		Assert.False(outcome.Succeeded);
		Assert.StartsWith("The last voice settings change could not be undone:", outcome.Problem);
		Assert.Equal(5, _settings.TextToSpeechSettings!.Rate);
		Assert.Single(_backups.List());
		Assert.Empty(_redoBackups.List());
	}

	[Fact]
	public void Redo_RedoesNothing_WhenTheSaveFails()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Undo();
		_manager.FailNextSave = true;

		var outcome = applier.Redo();

		Assert.False(outcome.Succeeded);
		Assert.StartsWith("The last voice settings undo could not be redone:", outcome.Problem);
		Assert.Equal(8, _settings.TextToSpeechSettings!.Rate);
		Assert.Single(_redoBackups.List());
		Assert.Empty(_backups.List());
	}

	[Fact]
	public void ClearAll_LeavesTheOtherKindAlone()
	{
		var applier = Applier();
		applier.Apply(Review(Rate(5)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Apply(Review(Rate(6)));
		_clock.Advance(TimeSpan.FromSeconds(1));
		applier.Undo();

		_redoBackups.ClearAll();

		Assert.Empty(_redoBackups.List());
		Assert.Single(_backups.List());
	}

	private VoiceSettingsApplier Applier() =>
		new(_settings, _manager, new VoiceSettingsChangeReviewer(_live), _backups, _redoBackups, () => _liveApplies++);

	private SettingsChangeReview Review(params ProposedSettingChange[] changes)
	{
		var review = new VoiceSettingsChangeReviewer(_live).Review(_settings, new ProposedChangeSet(changes, Array.Empty<string>()));
		Assert.Empty(review.Information);
		return review;
	}

	private static ProposedSettingChange Rate(int rate) =>
		new(SettingOperation.Set, "TextToSpeechSettings.Rate", rate);
}
