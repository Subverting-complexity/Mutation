using CognitiveSupport;
using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>
/// The voice settings command's two model calls (issue #478): the catalogue first, then the
/// current values of the paths the model chose; a reply that is not JSON is asked for once
/// more, then reported; and nothing a model says can get past the engine's checks.
/// </summary>
[Collection(ErrorLoggerCollection.Name)]
public class VoiceSettingsCommandTests
{
	private readonly FakeLiveSettingChoices _live = new();
	private readonly Settings _settings = VoiceSettingsTestData.Create();
	private readonly ScriptedLlmService _llm = new();

	private VoiceSettingsCommand Command() => new(_llm, new VoiceSettingsChangeReviewer(_live), _live);

	[Fact]
	public async Task Changing_the_speech_service_shows_that_one_change()
	{
		_llm.Replies.Enqueue("{\"paths\": [\"SpeechToTextSettings.ActiveSpeechToTextService\"]}");
		_llm.Replies.Enqueue("{\"changes\": [{\"operation\": \"set\", \"path\": \"SpeechToTextSettings.ActiveSpeechToTextService\", \"value\": \"OpenAI Whisper\"}]}");

		var result = await Command().WorkOutAsync("change my speech service to OpenAI Whisper", _settings);

		Assert.Null(result.Failure);
		var change = Assert.Single(result.Confirmation!.Changes);
		Assert.Equal("OpenAI Whisper", change.Change.NewValue);
		Assert.Equal("change my speech service to OpenAI Whisper", result.Confirmation.Instruction);
		Assert.Empty(result.Confirmation.Information);
		// Nothing is applied before the user accepts.
		Assert.Equal("Deepgram", _settings.SpeechToTextSettings!.ActiveSpeechToTextService);
	}

	[Fact]
	public async Task The_first_call_sends_the_catalogue_and_the_second_the_chosen_values()
	{
		_llm.Replies.Enqueue("{\"paths\": [\"TextToSpeechSettings.Rate\"]}");
		_llm.Replies.Enqueue("{\"changes\": []}");

		await Command().WorkOutAsync("make the reading rate faster", _settings);

		Assert.Equal(2, _llm.Calls.Count);
		string first = _llm.Calls[0].Last().Content;
		string second = _llm.Calls[1].Last().Content;
		Assert.Contains("catalogue", first);
		Assert.Contains("make the reading rate faster", first);
		Assert.DoesNotContain("\"value\"", first);
		Assert.Contains("\"current\"", second);
		Assert.Contains("TextToSpeechSettings.Rate", second);
		Assert.Contains("\"value\":8", second);
		Assert.All(_llm.Calls, call => Assert.Equal(LlmChatRole.System, call[0].Role));
		Assert.All(_llm.Models, model => Assert.Equal(LlmSettings.DefaultModel, model));
		Assert.All(_llm.EntryPoints, entry => Assert.Equal(LlmEntryPoint.VoiceSettingsCommand, entry));
	}

	[Fact]
	public async Task The_chosen_settings_command_model_is_used()
	{
		_settings.LlmSettings!.SettingsCommandModelName = "claude-sonnet-4-6";
		_llm.Replies.Enqueue("{\"paths\": []}");

		await Command().WorkOutAsync("do something", _settings);

		Assert.Equal("claude-sonnet-4-6", Assert.Single(_llm.Models));
	}

	[Fact]
	public async Task One_instruction_can_set_add_and_remove()
	{
		_llm.Replies.Enqueue("{\"paths\": [\"TextToSpeechSettings.Rate\", \"TranscriptFormatRules\", \"IntervalTimers\"]}");
		_llm.Replies.Enqueue("""
			{"changes": [
				{"operation": "set", "path": "TextToSpeechSettings.Rate", "value": 5},
				{"operation": "add", "path": "TranscriptFormatRules", "value": {"Find": "comma", "ReplaceWith": ","}},
				{"operation": "remove", "path": "IntervalTimers[0]"}
			]}
			""");

		var result = await Command().WorkOutAsync("slow down reading, add a comma rule and remove the stretch timer", _settings);

		Assert.Equal(3, result.Confirmation!.Changes.Count);
		Assert.Empty(result.Confirmation.Information);
	}

	[Fact]
	public async Task A_reply_that_is_not_JSON_is_asked_for_once_more()
	{
		_llm.Replies.Enqueue("Sure! I would change the rate.");
		_llm.Replies.Enqueue("{\"paths\": [\"TextToSpeechSettings.Rate\"]}");
		_llm.Replies.Enqueue("{\"changes\": [{\"operation\": \"set\", \"path\": \"TextToSpeechSettings.Rate\", \"value\": 9}]}");

		var result = await Command().WorkOutAsync("faster", _settings);

		Assert.Single(result.Confirmation!.Changes);
		Assert.Equal(3, _llm.Calls.Count);
		var retry = _llm.Calls[1];
		Assert.Equal(LlmChatRole.Assistant, retry[^2].Role);
		Assert.Equal(VoiceSettingsModelPrompts.NotJsonReminder, retry[^1].Content);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	public async Task Two_replies_in_a_row_that_are_not_JSON_are_a_failure(int goodRepliesFirst)
	{
		if (goodRepliesFirst == 1)
			_llm.Replies.Enqueue("{\"paths\": [\"TextToSpeechSettings.Rate\"]}");
		_llm.Replies.Enqueue("not json");
		_llm.Replies.Enqueue("still not json");

		var result = await Command().WorkOutAsync("faster", _settings);

		Assert.Null(result.Confirmation);
		Assert.Equal(VoiceSettingsMessages.ReplyNotJson, result.Failure);
	}

	[Fact]
	public async Task A_model_or_network_failure_is_reported_and_nothing_opens()
	{
		_llm.Failure = new HttpRequestException("No such host is known.");

		var result = await Command().WorkOutAsync("faster", _settings);

		Assert.Null(result.Confirmation);
		Assert.Equal("The AI model could not work out the change: No such host is known. Nothing was changed.", result.Failure);
	}

	[Fact]
	public async Task A_cancel_through_the_token_is_not_turned_into_a_failure()
	{
		using var cancel = new CancellationTokenSource();
		cancel.Cancel();
		_llm.Failure = new OperationCanceledException(cancel.Token);

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Command().WorkOutAsync("faster", _settings, cancel.Token));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("   ")]
	public async Task An_empty_transcript_is_a_failure_with_no_model_call(string? transcript)
	{
		var result = await Command().WorkOutAsync(transcript, _settings);

		Assert.Equal(VoiceSettingsMessages.NoInstruction, result.Failure);
		Assert.Empty(_llm.Calls);
	}

	[Fact]
	public async Task No_paths_shows_only_the_reasons_without_a_second_call()
	{
		_llm.Replies.Enqueue("{\"paths\": [], \"unresolved\": [\"Mutation has no setting for the weather, so it was not changed.\"]}");

		var result = await Command().WorkOutAsync("make it sunny", _settings);

		Assert.Single(_llm.Calls);
		Assert.False(result.Confirmation!.HasChangesToApply);
		Assert.Equal("Mutation has no setting for the weather, so it was not changed.", Assert.Single(result.Confirmation.Information));
	}

	[Fact]
	public async Task No_paths_and_no_reason_still_says_why()
	{
		_llm.Replies.Enqueue("{\"paths\": []}");

		var result = await Command().WorkOutAsync("hello", _settings);

		Assert.Equal(VoiceSettingsMessages.NothingMatched, Assert.Single(result.Confirmation!.Information));
	}

	[Fact]
	public async Task A_denied_change_the_model_proposes_is_refused_and_no_key_is_ever_sent()
	{
		_llm.Replies.Enqueue("{\"paths\": [\"ApiKeys.OpenAiApiKey\", \"SpeechToTextSettings.Services\"]}");
		_llm.Replies.Enqueue("{\"changes\": [{\"operation\": \"set\", \"path\": \"ApiKeys.OpenAiApiKey\", \"value\": \"sk-new\"}]}");

		var result = await Command().WorkOutAsync("set my OpenAI key to sk-new", _settings);

		Assert.False(result.Confirmation!.HasChangesToApply);
		Assert.NotEmpty(result.Confirmation.Information);
		foreach (var call in _llm.Calls)
		{
			foreach (var message in call)
			{
				foreach (string secret in VoiceSettingsTestData.Secrets)
					Assert.DoesNotContain(secret, message.Content);
			}
		}
	}

	[Fact]
	public async Task Reasons_from_both_calls_are_shown()
	{
		_llm.Replies.Enqueue("{\"paths\": [\"TextToSpeechSettings.Rate\"], \"unresolved\": [\"First reason.\"]}");
		_llm.Replies.Enqueue("{\"changes\": [], \"unresolved\": [\"Second reason.\"]}");

		var result = await Command().WorkOutAsync("faster and sunnier", _settings);

		Assert.Equal(new[] { "First reason.", "Second reason." }, result.Confirmation!.Information);
	}

	/// <summary>Answers each call with the next scripted reply, and records what was sent.</summary>
	private sealed class ScriptedLlmService : ILlmService
	{
		public Queue<string> Replies { get; } = new();

		public List<IList<LlmChatMessage>> Calls { get; } = new();

		public List<string> Models { get; } = new();

		public List<string?> EntryPoints { get; } = new();

		public Exception? Failure { get; set; }

		public Task<string> CreateChatCompletion(
			IList<LlmChatMessage> messages,
			string llmModelName,
			LlmRequestOptions? options = null,
			CancellationToken cancellationToken = default)
		{
			Calls.Add(messages.ToList());
			Models.Add(llmModelName);
			EntryPoints.Add(options?.EntryPoint);
			if (Failure is not null)
				throw Failure;
			return Task.FromResult(Replies.Count > 0 ? Replies.Dequeue() : "{}");
		}
	}
}
