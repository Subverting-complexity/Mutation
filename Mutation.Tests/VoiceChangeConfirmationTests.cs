using CognitiveSupport;
using Mutation.Ui.Core.VoiceSettings;
using Newtonsoft.Json.Linq;

namespace Mutation.Tests;

/// <summary>
/// Accepting in the confirmation window (issue #477): every row starts ticked, Accept
/// applies only the ticked rows, and a ticked change that needs an unticked one applies
/// nothing and says why.
/// </summary>
public class VoiceChangeConfirmationTests : IDisposable
{
	private readonly TempSettingsFile _file = new("voice-confirmation");
	private readonly FakeLiveSettingChoices _live = new();
	private readonly FixedWallClock _clock = new(new DateTimeOffset(2026, 12, 19, 18, 0, 0, TimeSpan.Zero));
	private readonly Settings _settings = VoiceSettingsTestData.Create();
	private readonly FakeVoiceSettingsManager _manager;
	private readonly SettingsBackupStore _backups;

	public VoiceChangeConfirmationTests()
	{
		_manager = new FakeVoiceSettingsManager(_file.FilePath);
		File.WriteAllText(_file.FilePath, VoiceSettingsTestData.Serialize(_settings));
		_backups = new SettingsBackupStore(_file.FilePath, _clock);
	}

	public void Dispose() => _file.Dispose();

	[Fact]
	public void EveryChangeStartsTicked()
	{
		var confirmation = Confirm(Rate(5), Volume(40));

		Assert.True(confirmation.HasChangesToApply);
		Assert.True(confirmation.Changes.All(r => r.IsTicked));
		Assert.Equal(2, confirmation.Ticked().Count);
	}

	[Fact]
	public void WithOnlyInformation_ThereIsNothingToApply()
	{
		var review = Reviewer().Review(_settings, new ProposedChangeSet(
			Array.Empty<ProposedSettingChange>(),
			new[] { "You asked for the AirPods microphone, but no match was found" }));

		var confirmation = new VoiceChangeConfirmation("use my AirPods", review);

		Assert.False(confirmation.HasChangesToApply);
		Assert.Equal("use my AirPods", confirmation.Instruction);
		Assert.Single(confirmation.Information);
	}

	[Fact]
	public void Accept_WithEveryRowTicked_AppliesThemAll()
	{
		var confirmation = Confirm(Rate(5), Volume(40));

		var outcome = Acceptance().Accept(confirmation);

		Assert.True(outcome.Succeeded);
		Assert.Equal(5, _settings.TextToSpeechSettings!.Rate);
		Assert.Equal(40, _settings.TextToSpeechSettings.Volume);
	}

	[Fact]
	public void Accept_AppliesOnlyTheTickedRows()
	{
		int volumeBefore = _settings.TextToSpeechSettings!.Volume;
		var confirmation = Confirm(Rate(5), Volume(40));
		confirmation.Changes[1].IsTicked = false;

		var outcome = Acceptance().Accept(confirmation);

		Assert.True(outcome.Succeeded);
		Assert.Equal(5, _settings.TextToSpeechSettings.Rate);
		Assert.Equal(volumeBefore, _settings.TextToSpeechSettings.Volume);
		Assert.Equal(1, _manager.Saves);
	}

	[Fact]
	public void Accept_WithNothingTicked_ChangesNothing()
	{
		var confirmation = Confirm(Rate(5));
		confirmation.Changes[0].IsTicked = false;

		var outcome = Acceptance().Accept(confirmation);

		Assert.False(outcome.Succeeded);
		Assert.Equal(VoiceSettingsMessages.NothingTicked, outcome.Problem);
		Assert.Equal(8, _settings.TextToSpeechSettings!.Rate);
		Assert.Equal(0, _manager.Saves);
		Assert.Empty(_backups.List());
	}

	[Fact]
	public void Accept_RefusesATickedChangeThatNeedsAnUntickedOne_AndSaysWhy()
	{
		var confirmation = Confirm(
			new ProposedSettingChange(SettingOperation.Add, "LlmSettings.Models", new JObject { ["Name"] = "claude-opus-5", ["Provider"] = "Anthropic" }),
			new ProposedSettingChange(SettingOperation.Set, "LlmSettings.Prompts[0].ModelName", "claude-opus-5"));
		confirmation.Changes[0].IsTicked = false;

		var outcome = Acceptance().Accept(confirmation);

		Assert.False(outcome.Succeeded);
		Assert.StartsWith("Nothing was changed, because the ticked changes do not work without the ones you unticked.", outcome.Problem);
		Assert.Contains("claude-opus-5", outcome.Problem);
		Assert.Equal("gpt-4.1", _settings.LlmSettings!.Prompts[0].ModelName);
		Assert.Equal(0, _manager.Saves);
		Assert.Empty(_backups.List());
	}

	[Fact]
	public void Accept_ReportsTheApplierProblem_WhenTheSaveFails()
	{
		var confirmation = Confirm(Rate(5));
		_manager.FailNextSave = true;

		var outcome = Acceptance().Accept(confirmation);

		Assert.False(outcome.Succeeded);
		Assert.StartsWith("Nothing was changed, because the settings could not be saved:", outcome.Problem);
		Assert.Equal(8, _settings.TextToSpeechSettings!.Rate);
	}

	private VoiceChangeConfirmation Confirm(params ProposedSettingChange[] changes)
	{
		var review = Reviewer().Review(_settings, new ProposedChangeSet(changes, Array.Empty<string>()));
		Assert.Empty(review.Information);
		return new VoiceChangeConfirmation("change my settings", review);
	}

	private VoiceSettingsChangeReviewer Reviewer() => new(_live);

	private VoiceChangeAcceptance Acceptance() =>
		new(_settings, Reviewer(), new VoiceSettingsApplier(_settings, _manager, Reviewer(), _backups, new SettingsBackupStore(_file.FilePath, _clock, SettingsBackupStore.BeforeUndoKind), null));

	private static ProposedSettingChange Rate(int rate) => new(SettingOperation.Set, "TextToSpeechSettings.Rate", rate);

	private static ProposedSettingChange Volume(int volume) => new(SettingOperation.Set, "TextToSpeechSettings.Volume", volume);
}
