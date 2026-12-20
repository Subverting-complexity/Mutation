using CognitiveSupport;
using Mutation.Ui.Core.VoiceSettings;
using Newtonsoft.Json.Linq;

namespace Mutation.Tests;

/// <summary>
/// Applying accepted voice changes and undoing them (issue #476): one dated backup per
/// applied set, only the newest ten kept, nothing applied when the backup cannot be written,
/// and undo putting the settings back exactly as they were.
/// </summary>
public class VoiceSettingsApplierTests : IDisposable
{
	private readonly TempSettingsFile _file = new("voice-settings");
	private readonly FakeLiveSettingChoices _live = new();
	private readonly FixedWallClock _clock = new(new DateTimeOffset(2026, 12, 19, 15, 30, 0, TimeSpan.Zero));
	private readonly Settings _settings = VoiceSettingsTestData.Create();
	private readonly FakeVoiceSettingsManager _manager;
	private readonly SettingsBackupStore _backups;
	private int _liveApplies;

	public VoiceSettingsApplierTests()
	{
		_manager = new FakeVoiceSettingsManager(_file.FilePath);
		File.WriteAllText(_file.FilePath, VoiceSettingsTestData.Serialize(_settings));
		_backups = new SettingsBackupStore(_file.FilePath, _clock);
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

	private VoiceSettingsApplier Applier() =>
		new(_settings, _manager, new VoiceSettingsChangeReviewer(_live), _backups, () => _liveApplies++);

	private SettingsChangeReview Review(params ProposedSettingChange[] changes)
	{
		var review = new VoiceSettingsChangeReviewer(_live).Review(_settings, new ProposedChangeSet(changes, Array.Empty<string>()));
		Assert.Empty(review.Information);
		return review;
	}

	private static ProposedSettingChange Rate(int rate) =>
		new(SettingOperation.Set, "TextToSpeechSettings.Rate", rate);
}
