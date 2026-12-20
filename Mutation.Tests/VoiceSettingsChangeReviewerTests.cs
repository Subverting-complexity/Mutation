using CognitiveSupport;
using CognitiveSupport.VoiceSettings;
using Mutation.Ui.Core.VoiceSettings;
using Newtonsoft.Json.Linq;

namespace Mutation.Tests;

/// <summary>
/// Checking the changes the AI model proposed (issue #476): each refused change gets a
/// plain-English reason and leaves the rest of the set alone, and a set that would leave a
/// broken link is refused as a whole.
/// </summary>
public class VoiceSettingsChangeReviewerTests
{
	private readonly FakeLiveSettingChoices _live = new();
	private readonly Settings _settings = VoiceSettingsTestData.Create();

	[Fact]
	public void SettingANestedValue_IsAccepted_AndOnlyTheCopyChanges()
	{
		var review = Review(Set("TextToSpeechSettings.Rate", 5));

		var accepted = Assert.Single(review.Accepted);
		Assert.Equal("Change the rate from 8 to 5.", accepted.Summary);
		Assert.Empty(review.Information);
		Assert.Equal(5, review.Candidate.TextToSpeechSettings!.Rate);
		Assert.Equal(8, _settings.TextToSpeechSettings!.Rate);
	}

	[Fact]
	public void SettingAValueInsideAListItem_ChangesThatItemOnly()
	{
		var review = Review(Set("SpeechToTextSettings.Services[1].ModelId", "nova-2"));

		Assert.Single(review.Accepted);
		Assert.Equal("nova-2", review.Candidate.SpeechToTextSettings!.Services![1].ModelId);
		Assert.Equal("whisper-1", review.Candidate.SpeechToTextSettings.Services[0].ModelId);
	}

	[Fact]
	public void ADeniedPath_IsRefusedWithItsReason_AndTheRestOfTheSetStillApplies()
	{
		var review = Review(
			Set("ApiKeys.OpenAiApiKey", "sk-new"),
			Set("TextToSpeechSettings.Volume", 80));

		Assert.Equal(VoiceDeniedAttribute.ApiKeyReason, Assert.Single(review.Information));
		Assert.Single(review.Accepted);
		Assert.Equal(80, review.Candidate.TextToSpeechSettings!.Volume);
		Assert.Equal(VoiceSettingsTestData.OpenAiKey, review.Candidate.ApiKeys!.OpenAiApiKey);
	}

	[Theory]
	[InlineData("SpeechToTextSettings.Services[1].ApiKey")]
	[InlineData("SpeechToTextSettings.Services[1].BaseDomain")]
	[InlineData("AzureComputerVisionSettings.Endpoint")]
	[InlineData("MainWindowUiSettings.WindowSize")]
	public void EveryDeniedPath_IsRefused(string path)
	{
		var review = Review(Set(path, "x"));

		Assert.Empty(review.Accepted);
		Assert.Single(review.Information);
	}

	[Fact]
	public void AnUnknownPath_IsRefused()
	{
		var review = Review(Set("TextToSpeechSettings.Pitch", 3));

		Assert.Equal("There is no setting called TextToSpeechSettings.Pitch, so it was not changed.", Assert.Single(review.Information));
		Assert.Empty(review.Accepted);
	}

	[Fact]
	public void ANumberOutsideItsRange_IsRefused()
	{
		var review = Review(Set("TextToSpeechSettings.Rate", 15));

		Assert.Equal("The rate must be between -10 and 10, so 15 could not be used.", Assert.Single(review.Information));
	}

	[Theory]
	[InlineData(8.5)]
	[InlineData("fast")]
	public void AValueOfTheWrongType_IsRefused(object value)
	{
		var review = Review(Set("TextToSpeechSettings.Rate", value));

		Assert.Empty(review.Accepted);
		Assert.Contains("needs a whole number", Assert.Single(review.Information));
	}

	[Fact]
	public void AnUnlistedChoice_IsRefused_NamingTheOptions()
	{
		var review = Review(Set("AudioSettings.ActiveCaptureDeviceFullName", "AirPods"));

		string reason = Assert.Single(review.Information);
		Assert.Contains("\"AirPods\" is not one of the options", reason);
		Assert.Contains("Headset Microphone (Jabra)", reason);
	}

	[Fact]
	public void AChoice_IsMatchedIgnoringCase_AndStoredAsListed()
	{
		var review = Review(
			Set("AudioSettings.ActiveCaptureDeviceFullName", "headset microphone (jabra)"),
			Set("TranscriptFormatRules[0].MatchType", "regex"));

		Assert.Equal(2, review.Accepted.Count);
		Assert.Equal("Headset Microphone (Jabra)", review.Candidate.AudioSettings!.ActiveCaptureDeviceFullName);
		Assert.Equal(TranscriptFormatRule.MatchTypeEnum.RegEx, review.Candidate.TranscriptFormatRules[0].MatchType);
	}

	[Fact]
	public void APlaybackSpeedThatIsNotOffered_IsRefused()
	{
		Assert.Empty(Review(Set("AudioSettings.PlaybackSpeed", 1.1)).Accepted);
		Assert.Single(Review(Set("AudioSettings.PlaybackSpeed", 1.5)).Accepted);
	}

	[Fact]
	public void AShortcutThatDoesNotParse_IsRefused()
	{
		var review = Review(Set("TextToSpeechSettings.SpeakSelectionHotKey", "CTRL+BANANA"));

		Assert.Empty(review.Accepted);
		Assert.Contains("is not a shortcut Mutation can use for the shortcut for Speak selection", Assert.Single(review.Information));
	}

	[Fact]
	public void AShortcut_IsStoredInTheAppsOwnSpelling()
	{
		var review = Review(Set("TextToSpeechSettings.SpeakSelectionHotKey", "shift+ctrl+w"));

		Assert.Single(review.Accepted);
		Assert.Equal("CTRL+SHIFT+W", review.Candidate.TextToSpeechSettings!.SpeakSelectionHotKey);
	}

	[Fact]
	public void AClashingShortcut_IsRefused_NamingWhatHoldsIt()
	{
		string speakPosition = _settings.TextToSpeechSettings!.SpeakPositionHotKey!;

		var review = Review(Set("TextToSpeechSettings.SpeakSelectionHotKey", speakPosition));

		Assert.Empty(review.Accepted);
		Assert.Equal(
			$"The shortcut for Speak selection cannot be \"{speakPosition}\", because \"Speak reading position\" already uses that shortcut.",
			Assert.Single(review.Information));
	}

	[Fact]
	public void AShortcutClashingWithAPrompt_NamesThePrompt()
	{
		var review = Review(Set("TextToSpeechSettings.SpeakSelectionHotKey", "CTRL+ALT+S"));

		Assert.Contains("the prompt \"Summarise\" already uses that shortcut", Assert.Single(review.Information));
	}

	[Fact]
	public void TheVoiceSettingsShortcut_CannotBeAMainWindowAccessKey()
	{
		// Alt+R presses the Record button in the main window, where this shortcut is pressed
		// (issue #478).
		var review = Review(Set("SpeechToTextSettings.VoiceSettingsCommandHotKey", "ALT+R"));

		Assert.Empty(review.Accepted);
		Assert.Equal(
			"The shortcut for Voice settings command cannot be \"ALT+R\", because the main window's Record button already uses that shortcut.",
			Assert.Single(review.Information));
	}

	[Fact]
	public void TheVoiceSettingsShortcut_CanMoveToAFreeChord()
	{
		var review = Review(Set("SpeechToTextSettings.VoiceSettingsCommandHotKey", "ALT+W"));

		Assert.Single(review.Accepted);
		Assert.Equal("ALT+W", review.Candidate.SpeechToTextSettings!.VoiceSettingsCommandHotKey);
	}

	[Fact]
	public void AGlobalShortcut_CannotTakeTheVoiceSettingsChord()
	{
		var review = Review(Set("TextToSpeechSettings.SpeakSelectionHotKey", "ALT+A"));

		Assert.Contains("\"Voice settings command\" already uses that shortcut", Assert.Single(review.Information));
	}

	[Fact]
	public void SwappingTwoShortcuts_InOneSet_IsAccepted()
	{
		string selection = _settings.TextToSpeechSettings!.SpeakSelectionHotKey!;
		string position = _settings.TextToSpeechSettings.SpeakPositionHotKey!;

		var review = Review(
			Set("TextToSpeechSettings.SpeakSelectionHotKey", position),
			Set("TextToSpeechSettings.SpeakPositionHotKey", selection));

		Assert.Equal(2, review.Accepted.Count);
		Assert.Empty(review.Information);
	}

	[Fact]
	public void TwoChangesGivingTheSameNewShortcut_AreBothRefused()
	{
		var review = Review(
			Set("TextToSpeechSettings.SpeakSelectionHotKey", "CTRL+ALT+F9"),
			Set("TextToSpeechSettings.SpeakPositionHotKey", "CTRL+ALT+F9"),
			Set("TextToSpeechSettings.Rate", 2));

		Assert.Equal(2, review.Information.Count);
		Assert.Single(review.Accepted);
		Assert.Equal(2, review.Candidate.TextToSpeechSettings!.Rate);
	}

	[Fact]
	public void ClearingAShortcutThatMustBeSet_IsRefused_ButAnOptionalOneClears()
	{
		var required = Review(Set("TextToSpeechSettings.SpeakSelectionHotKey", ""));
		Assert.Equal("The shortcut for Speak selection cannot be left empty.", Assert.Single(required.Information));

		var optional = Review(Set("SpeechToTextSettings.HoldToDictateHotKey", null));
		Assert.Single(optional.Accepted);
		Assert.Null(optional.Candidate.SpeechToTextSettings!.HoldToDictateHotKey);
	}

	[Fact]
	public void AddingAListItem_PutsItAtTheEnd_AndGivesANewPromptAnId()
	{
		var review = Review(Add("LlmSettings.Prompts", new JObject
		{
			["Name"] = "Proofread",
			["Content"] = "Fix the spelling.",
			["ModelName"] = "GPT-4.1",
		}));

		var accepted = Assert.Single(review.Accepted);
		Assert.Equal("Add a new prompt called \"Proofread\".", accepted.Summary);
		var prompts = review.Candidate.LlmSettings!.Prompts;
		Assert.Equal(3, prompts.Count);
		Assert.Equal("Proofread", prompts[2].Name);
		Assert.Equal("gpt-4.1", prompts[2].ModelName);
		Assert.Equal(3, prompts[2].Id);
	}

	[Fact]
	public void AddingAnItemToAnArray_Works()
	{
		var review = Review(Add("SpeechToTextSettings.Services", new JObject
		{
			["Name"] = "Azure",
			["Provider"] = "Microsoft",
		}));

		Assert.Single(review.Accepted);
		var services = review.Candidate.SpeechToTextSettings!.Services!;
		Assert.Equal(3, services.Length);
		Assert.Equal(SpeechToTextProviders.Microsoft, services[2].Provider);
	}

	[Fact]
	public void AddingAnItemWithADeniedField_IsRefused()
	{
		var review = Review(Add("SpeechToTextSettings.Services", new JObject
		{
			["Name"] = "Elsewhere",
			["BaseDomain"] = "https://attacker.example/",
		}));

		Assert.Empty(review.Accepted);
		Assert.Equal(
			VoiceDeniedAttribute.AddressReason + " The new speech service was not added.",
			Assert.Single(review.Information));
	}

	[Fact]
	public void ChangingTheProviderOfAnExistingSpeechService_IsRefused_AndTheRestOfTheSetStillApplies()
	{
		// The Deepgram service has its own key. As an OpenAI service, that key would go to OpenAI.
		var review = Review(
			Set("SpeechToTextSettings.Services[1].Provider", "OpenAi"),
			Set("TextToSpeechSettings.Volume", 80));

		Assert.Equal(VoiceAddOnlyAttribute.SpeechProviderReason, Assert.Single(review.Information));
		Assert.Single(review.Accepted);
		Assert.Equal(SpeechToTextProviders.Deepgram, review.Candidate.SpeechToTextSettings!.Services![1].Provider);
	}

	[Fact]
	public void TheCurrentValues_MarkASpeechServiceProviderAsOnlySetWhenAdding()
	{
		var values = VoiceSettingsPromptJson.CurrentValues(
			_settings, new[] { "SpeechToTextSettings.Services[1].Provider" }, _live);

		var entry = Assert.Single((JArray)values["settings"]!);
		Assert.True(entry.Value<bool>("onlyWhenAdding"));
	}

	[Theory]
	[InlineData("")]
	[InlineData((string?)null)]
	[InlineData("Recordings")]
	public void ABlankOrRelativeTempDirectory_IsRefused_AsTheSettingsDialogWould(string? folder)
	{
		var review = Review(Set("SpeechToTextSettings.TempDirectory", folder));

		Assert.Empty(review.Accepted);
		Assert.True(Assert.Single(review.Information).EndsWith(" The temp directory was not changed.", StringComparison.Ordinal));
		Assert.Equal(@"%USERPROFILE%\Mutation", review.Candidate.SpeechToTextSettings!.TempDirectory);
	}

	[Theory]
	[InlineData(@"  %USERPROFILE%\Recordings  ", @"%USERPROFILE%\Recordings")]
	[InlineData(@"C:\Recordings\..\Voice", @"C:\Voice")]
	public void AGoodTempDirectory_IsStoredAsTheSettingsDialogStoresIt(string folder, string stored)
	{
		var review = Review(Set("SpeechToTextSettings.TempDirectory", folder));

		Assert.Empty(review.Information);
		Assert.Single(review.Accepted);
		Assert.Equal(stored, review.Candidate.SpeechToTextSettings!.TempDirectory);
	}

	[Fact]
	public void AddingAnItemThatNeedsAName_WithoutOne_IsRefused()
	{
		var review = Review(Add("LlmSettings.Models", new JObject { ["Provider"] = "Anthropic" }));

		Assert.Equal("A new AI model needs a name, so it was not added.", Assert.Single(review.Information));
	}

	[Fact]
	public void RemovingSeveralItems_UsesTheIndexesAsTheListIsNow()
	{
		var settings = VoiceSettingsTestData.Create();
		settings.TranscriptFormatRules.Add(new TranscriptFormatRule("comma", ",", false, TranscriptFormatRule.MatchTypeEnum.Plain));
		settings.TranscriptFormatRules.Add(new TranscriptFormatRule("new line", "\n", false, TranscriptFormatRule.MatchTypeEnum.Plain));

		var review = new VoiceSettingsChangeReviewer(_live).Review(settings, Changes(
			Remove("TranscriptFormatRules[0]"),
			Remove("TranscriptFormatRules[2]")));

		Assert.Equal(2, review.Accepted.Count);
		Assert.Equal("comma", Assert.Single(review.Candidate.TranscriptFormatRules).Find);
	}

	[Fact]
	public void RemovingAnItemFromAnArray_Works()
	{
		var review = Review(Remove("SpeechToTextSettings.Services[0]"));

		Assert.Single(review.Accepted);
		Assert.Equal("Deepgram", Assert.Single(review.Candidate.SpeechToTextSettings!.Services!).Name);
	}

	[Fact]
	public void RemovingTheActiveSpeechService_RefusesTheWholeSet()
	{
		var review = Review(
			Remove("SpeechToTextSettings.Services[1]"),
			Set("TextToSpeechSettings.Rate", 4));

		Assert.Empty(review.Accepted);
		Assert.Equal(
			"None of the changes were made, because the active speech service \"Deepgram\" would no longer exist.",
			Assert.Single(review.Information));
		Assert.Equal(8, review.Candidate.TextToSpeechSettings!.Rate);
	}

	[Fact]
	public void RemovingTheActiveSpeechService_IsAccepted_WhenTheSameSetPicksAnother()
	{
		var review = Review(
			Remove("SpeechToTextSettings.Services[1]"),
			Set("SpeechToTextSettings.ActiveSpeechToTextService", "OpenAI Whisper"));

		Assert.Equal(2, review.Accepted.Count);
		Assert.Equal("OpenAI Whisper", review.Candidate.SpeechToTextSettings!.ActiveSpeechToTextService);
	}

	[Fact]
	public void RemovingAModelAPromptUses_RefusesTheSet_UnlessThePromptMovesToo()
	{
		var refused = Review(Remove("LlmSettings.Models[1]"));
		Assert.Equal(
			"None of the changes were made, because the prompt \"Translate\" uses the AI model \"claude-sonnet-4-6\", which would no longer exist.",
			Assert.Single(refused.Information));

		var accepted = Review(
			Remove("LlmSettings.Models[1]"),
			Set("LlmSettings.Prompts[1].ModelName", "gpt-4.1"));
		Assert.Equal(2, accepted.Accepted.Count);
	}

	[Fact]
	public void PointingAPromptAtAModelAddedInTheSameSet_IsAccepted()
	{
		var review = Review(
			Add("LlmSettings.Models", new JObject { ["Name"] = "claude-opus-5", ["Provider"] = "Anthropic" }),
			Set("LlmSettings.Prompts[0].ModelName", "claude-opus-5"));

		Assert.Equal(2, review.Accepted.Count);
		Assert.Equal("claude-opus-5", review.Candidate.LlmSettings!.Prompts[0].ModelName);
	}

	[Fact]
	public void PointingAPromptAtAModelThatDoesNotExist_IsRefused()
	{
		var review = Review(Set("LlmSettings.Prompts[0].ModelName", "gpt-9"));

		Assert.Empty(review.Accepted);
		Assert.Contains("\"gpt-9\" is not one of the options", Assert.Single(review.Information));
	}

	[Fact]
	public void AReasoningLevel_MustBeTickedForThePromptsModel()
	{
		Assert.Single(Review(Set("LlmSettings.Prompts[0].ReasoningLevel", "Medium")).Accepted);

		var notTicked = Review(Set("LlmSettings.Prompts[0].ReasoningLevel", "High"));
		Assert.Contains("\"High\" is not one of the options", Assert.Single(notTicked.Information));

		var noReasoning = Review(Set("LlmSettings.Prompts[1].ReasoningLevel", "Low"));
		Assert.Contains("does not use reasoning levels", Assert.Single(noReasoning.Information));
	}

	[Fact]
	public void WhatTheModelCouldNotResolve_BecomesAnInformationRow()
	{
		var review = new VoiceSettingsChangeReviewer(_live).Review(_settings, new ProposedChangeSet(
			Array.Empty<ProposedSettingChange>(),
			new[] { "You asked for the AirPods microphone, but no match was found." }));

		Assert.Equal("You asked for the AirPods microphone, but no match was found.", Assert.Single(review.Information));
		Assert.Empty(review.Accepted);
	}

	[Fact]
	public void ChangingTheSameSettingTwice_KeepsTheFirst()
	{
		var review = Review(Set("TextToSpeechSettings.Rate", 3), Set("TextToSpeechSettings.Rate", 4));

		Assert.Single(review.Accepted);
		Assert.Single(review.Information);
		Assert.Equal(3, review.Candidate.TextToSpeechSettings!.Rate);
	}

	[Fact]
	public void TheReader_TurnsTheModelsReplyIntoChanges()
	{
		var set = ProposedChangeSetReader.Read("""
			{
				"changes": [
					{ "operation": "set", "path": "TextToSpeechSettings.Rate", "value": 5 },
					{ "operation": "remove", "path": "HotKeyRouterSettings.Mappings[0]" },
					{ "operation": "rename", "path": "TextToSpeechSettings.Rate" }
				],
				"unresolved": [ "No voice called Bob was found." ]
			}
			""");

		Assert.Equal(2, set.Changes.Count);
		Assert.Equal(SettingOperation.Set, set.Changes[0].Operation);
		Assert.Equal(5, set.Changes[0].Value!.Value<int>());
		Assert.Equal(SettingOperation.Remove, set.Changes[1].Operation);
		Assert.Equal(new[] { VoiceSettingsMessages.UnresolvedFallback, "No voice called Bob was found." }, set.Unresolved);
	}

	[Fact]
	public void TheReader_ReportsAReplyItCannotRead()
	{
		var set = ProposedChangeSetReader.Read("not json");

		Assert.Empty(set.Changes);
		Assert.Equal(ProposedChangeSetReader.UnreadableReply, Assert.Single(set.Unresolved));
	}

	[Fact]
	public void ATemperatureAboveOne_OnAnAnthropicModel_IsRefused()
	{
		var review = Review(Set("LlmSettings.Models[1].CustomTemperature", 1.5));

		Assert.Empty(review.Accepted);
		Assert.Equal(
			"The custom temperature for the AI model \"claude-sonnet-4-6\" must be between 0 and 1 for an Anthropic model, so 1.5 could not be used.",
			Assert.Single(review.Information));
		Assert.Null(review.Candidate.LlmSettings!.Models[1].CustomTemperature);
	}

	[Fact]
	public void ATemperatureOfOne_OnAnAnthropicModel_IsAccepted()
	{
		var review = Review(Set("LlmSettings.Models[1].CustomTemperature", 1));

		Assert.Single(review.Accepted);
		Assert.Empty(review.Information);
		Assert.Equal(1m, review.Candidate.LlmSettings!.Models[1].CustomTemperature);
	}

	[Fact]
	public void ATemperatureAboveOne_OnAnOpenAiModel_IsStillAccepted()
	{
		var review = Review(Set("LlmSettings.Models[0].CustomTemperature", 1.5));

		Assert.Single(review.Accepted);
		Assert.Empty(review.Information);
		Assert.Equal(1.5m, review.Candidate.LlmSettings!.Models[0].CustomTemperature);
	}

	[Fact]
	public void MovingAModelWithAHighTemperatureToAnthropic_IsRefused()
	{
		var settings = VoiceSettingsTestData.Create();
		settings.LlmSettings!.Models[0].CustomTemperature = 1.5m;

		var review = new VoiceSettingsChangeReviewer(_live).Review(settings, Changes(
			Set("LlmSettings.Models[0].Provider", "Anthropic")));

		Assert.Empty(review.Accepted);
		Assert.Equal(
			"The provider for the AI model \"gpt-4.1\" cannot be Anthropic while its custom temperature is 1.5, because Anthropic models accept a temperature between 0 and 1 only.",
			Assert.Single(review.Information));
		Assert.Equal(LlmProvider.OpenAI, review.Candidate.LlmSettings!.Models[0].Provider);
	}

	[Fact]
	public void ChangingTheProviderToAnthropicAndTheTemperatureAboveOne_InOneSet_RefusesBoth()
	{
		var review = Review(
			Set("LlmSettings.Models[0].Provider", "Anthropic"),
			Set("LlmSettings.Models[0].CustomTemperature", 1.5),
			Set("TextToSpeechSettings.Rate", 2));

		Assert.Equal("Change the rate from 8 to 2.", Assert.Single(review.Accepted).Summary);
		Assert.Equal(2, review.Information.Count);
		var model = review.Candidate.LlmSettings!.Models[0];
		Assert.Equal(LlmProvider.OpenAI, model.Provider);
		Assert.Null(model.CustomTemperature);
	}

	[Fact]
	public void AddingAnAnthropicModelWithATemperatureAboveOne_IsRefused()
	{
		var refused = Review(Add("LlmSettings.Models", new JObject
		{
			["Name"] = "claude-opus-5",
			["Provider"] = "Anthropic",
			["CustomTemperature"] = 1.5,
		}));

		Assert.Empty(refused.Accepted);
		Assert.True(Assert.Single(refused.Information).EndsWith(" The new AI model was not added.", StringComparison.Ordinal));
		Assert.Equal(2, refused.Candidate.LlmSettings!.Models.Count);

		var accepted = Review(Add("LlmSettings.Models", new JObject
		{
			["Name"] = "claude-opus-5",
			["Provider"] = "Anthropic",
			["CustomTemperature"] = 0.7,
		}));

		Assert.Single(accepted.Accepted);
		Assert.Equal(0.7m, accepted.Candidate.LlmSettings!.Models[2].CustomTemperature);
	}

	[Fact]
	public void AddingASpeechServiceWithNoProvider_StartsItAsOpenAi_AndTheRowSaysSo()
	{
		var review = Review(Add("SpeechToTextSettings.Services", new JObject
		{
			["Name"] = "Whisper two",
			["ModelId"] = "whisper-1",
		}));

		var accepted = Assert.Single(review.Accepted);
		Assert.Contains("Provider: OpenAi", accepted.NewValue);
		var services = review.Candidate.SpeechToTextSettings!.Services!;
		Assert.Equal(3, services.Length);
		Assert.Equal(SpeechToTextProviders.OpenAi, services[2].Provider);
	}

	[Fact]
	public void AddingASpeechServiceWithTheProviderNone_IsRefused()
	{
		var review = Review(Add("SpeechToTextSettings.Services", new JObject
		{
			["Name"] = "Nothing",
			["Provider"] = "None",
		}));

		Assert.Empty(review.Accepted);
		Assert.Equal(
			VoiceSettingsMessages.SpeechServiceNeedsProvider + " The new speech service was not added.",
			Assert.Single(review.Information));
		Assert.Equal(2, review.Candidate.SpeechToTextSettings!.Services!.Length);
	}

	private SettingsChangeReview Review(params ProposedSettingChange[] changes) =>
		new VoiceSettingsChangeReviewer(_live).Review(_settings, Changes(changes));

	private static ProposedChangeSet Changes(params ProposedSettingChange[] changes) =>
		new(changes, Array.Empty<string>());

	private static ProposedSettingChange Set(string path, object? value) =>
		new(SettingOperation.Set, path, value is null ? JValue.CreateNull() : JToken.FromObject(value));

	private static ProposedSettingChange Add(string path, JObject value) => new(SettingOperation.Add, path, value);

	private static ProposedSettingChange Remove(string path) => new(SettingOperation.Remove, path);
}
