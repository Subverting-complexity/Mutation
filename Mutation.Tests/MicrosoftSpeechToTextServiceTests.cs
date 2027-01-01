using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using CognitiveSupport;

namespace Mutation.Tests;

/// <summary>
/// Issue #460: Microsoft MAI-Transcribe through the Azure Speech fast transcription API.
/// A fake <see cref="HttpMessageHandler"/> stands in for Azure, so these pin the request the
/// service sends, how it reads the answer, and which failures it retries — everything short
/// of a live call, which needs an Azure resource.
/// </summary>
public class MicrosoftSpeechToTextServiceTests
{
	private const string Endpoint = "https://myresource.cognitiveservices.azure.com";
	private const string Key = "0123456789abcdef0123456789abcdef";
	private const int BaseTimeoutSeconds = 10;

	private static string WriteAudioFile(string extension = ".ogg")
	{
		string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + extension);
		File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4 });
		return path;
	}

	private static (MicrosoftSpeechToTextService Service, FakeHandler Handler, RecordingClock Clock, List<int> Announced)
		CreateService(string? endpoint, string? modelId, params Func<int, HttpResponseMessage>[] replies)
	{
		var handler = new FakeHandler(replies);
		var clock = new RecordingClock();
		var announced = new List<int>();
		var service = new MicrosoftSpeechToTextService(
			"Microsoft",
			new HttpClient(handler),
			endpoint,
			Key,
			modelId,
			BaseTimeoutSeconds,
			clock,
			announced.Add);
		return (service, handler, clock, announced);
	}

	private static (MicrosoftSpeechToTextService Service, FakeHandler Handler, RecordingClock Clock, List<int> Announced)
		CreateService(params Func<int, HttpResponseMessage>[] replies) =>
		CreateService(Endpoint, null, replies);

	private static HttpResponseMessage Transcript(string text) =>
		Json(HttpStatusCode.OK, JsonSerializer.Serialize(new
		{
			durationMilliseconds = 1000,
			combinedPhrases = new[] { new { text } },
			phrases = Array.Empty<object>(),
		}));

	private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
		new(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

	private static HttpResponseMessage Error(HttpStatusCode status, string code, string message = "details", string? retryAfter = null)
	{
		var response = Json(status, JsonSerializer.Serialize(new { error = new { code, message } }));
		if (retryAfter is not null)
			response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
		return response;
	}

	private static async Task<T> WithAudio<T>(Func<string, Task<T>> run, string extension = ".ogg")
	{
		string path = WriteAudioFile(extension);
		try { return await run(path); }
		finally { File.Delete(path); }
	}

	// --- Request shape ---

	[Fact]
	public async Task TheRequestGoesToTheFastTranscriptionEndpointWithTheKeyHeader()
	{
		var (service, handler, _, _) = CreateService(Endpoint + "/ ", null, _ => Transcript("hello"));

		await WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None));

		var request = Assert.Single(handler.Requests);
		Assert.Equal(HttpMethod.Post, request.Method);
		// The trailing slash and space on the configured endpoint are trimmed, not doubled.
		Assert.Equal(
			"https://myresource.cognitiveservices.azure.com/speechtotext/transcriptions:transcribe?api-version=2025-10-15",
			request.Uri);
		Assert.Equal(Key, request.SubscriptionKey);
		Assert.Equal("multipart/form-data", request.ContentType);
	}

	[Fact]
	public async Task TheAudioPartCarriesTheFileAndItsName()
	{
		var (service, handler, _, _) = CreateService(_ => Transcript("hello"));

		string fileName = null!;
		await WithAudio(path =>
		{
			fileName = Path.GetFileName(path);
			return service.ConvertAudioToText("", path, CancellationToken.None);
		}, ".mp3");

		var audio = handler.Requests[0].Parts["audio"];
		Assert.Equal(new byte[] { 1, 2, 3, 4 }, audio.Bytes);
		Assert.Equal(fileName, audio.FileName);
		Assert.Equal("application/octet-stream", audio.ContentType);
	}

	[Fact]
	public async Task TheDefinitionNamesTheDefaultModelInEnhancedModeAndNoLocales()
	{
		var (service, handler, _, _) = CreateService(_ => Transcript("hello"));

		await WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None));

		using var definition = JsonDocument.Parse(handler.Requests[0].Parts["definition"].Text);
		var root = definition.RootElement;
		Assert.True(root.GetProperty("enhancedMode").GetProperty("enabled").GetBoolean());
		Assert.Equal("MAI-Transcribe-2.5", root.GetProperty("enhancedMode").GetProperty("model").GetString());
		// No locales, so the model detects the language; no phrase list without terms.
		Assert.False(root.TryGetProperty("locales", out _));
		Assert.False(root.TryGetProperty("phraseList", out _));
	}

	// With no keyterms: line the whole prompt is the list (issue #465).
	[Fact]
	public async Task APlainCommaListReachesTheRequestAsAPhraseList()
	{
		var (service, handler, _, _) = CreateService(_ => Transcript("hello"));

		await WithAudio(path => service.ConvertAudioToText("Adrienne, Kobus,\r\nMutation.", path, CancellationToken.None));

		using var definition = JsonDocument.Parse(handler.Requests[0].Parts["definition"].Text);
		var phrases = definition.RootElement.GetProperty("phraseList").GetProperty("phrases")
			.EnumerateArray().Select(p => p.GetString()!).ToArray();
		Assert.Equal(["Adrienne", "Kobus", "Mutation"], phrases);
	}

	[Theory]
	[InlineData("MAI-Transcribe-2", "MAI-Transcribe-2")]
	[InlineData("  MAI-Transcribe-2.5  ", "MAI-Transcribe-2.5")]
	[InlineData("", "MAI-Transcribe-2.5")]
	[InlineData("   ", "MAI-Transcribe-2.5")]
	public async Task TheConfiguredModelIsNamed(string configured, string expected)
	{
		var (service, handler, _, _) = CreateService(Endpoint, configured, _ => Transcript("hello"));

		await WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None));

		using var definition = JsonDocument.Parse(handler.Requests[0].Parts["definition"].Text);
		Assert.Equal(expected, definition.RootElement.GetProperty("enhancedMode").GetProperty("model").GetString());
	}

	[Fact]
	public async Task KeytermsReachTheRequestAsAPhraseListAndTheRestOfThePromptDoesNot()
	{
		var (service, handler, _, _) = CreateService(_ => Transcript("hello"));

		await WithAudio(path => service.ConvertAudioToText(
			"Please punctuate carefully.\r\nkeyterms: Dr. Bosch, Mutation, ZoomText.",
			path,
			CancellationToken.None));

		string text = handler.Requests[0].Parts["definition"].Text;
		using var definition = JsonDocument.Parse(text);
		var phrases = definition.RootElement.GetProperty("phraseList").GetProperty("phrases")
			.EnumerateArray().Select(p => p.GetString()!).ToArray();
		Assert.Equal(["Dr. Bosch", "Mutation", "ZoomText"], phrases);
		Assert.DoesNotContain("punctuate", text);
	}

	// Issue #499: Azure masks swear words with asterisks unless told not to.
	[Fact]
	public async Task TheDefaultDefinitionIsExactlyTheProfanityFilterOffAndEnhancedMode()
	{
		var (service, handler, _, _) = CreateService(_ => Transcript("hello"));

		await WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None));

		var sent = JsonNode.Parse(handler.Requests[0].Parts["definition"].Text);
		var expected = JsonNode.Parse("""
			{ "profanityFilterMode": "None", "enhancedMode": { "enabled": true, "model": "MAI-Transcribe-2.5" } }
			""");
		Assert.True(JsonNode.DeepEquals(expected, sent), $"The definition sent was {sent?.ToJsonString()}");
	}

	[Theory]
	[InlineData("MAI-Transcribe-2", "", false)]
	[InlineData("", "keyterms: Dr. Bosch, Mutation.", true)]
	public async Task TheProfanityFilterIsOffWhateverTheModelAndPrompt(string configured, string prompt, bool hasPhraseList)
	{
		var (service, handler, _, _) = CreateService(Endpoint, configured, _ => Transcript("hello"));

		await WithAudio(path => service.ConvertAudioToText(prompt, path, CancellationToken.None));

		using var definition = JsonDocument.Parse(handler.Requests[0].Parts["definition"].Text);
		var root = definition.RootElement;
		Assert.Equal("None", root.GetProperty("profanityFilterMode").GetString());
		Assert.Equal(hasPhraseList, root.TryGetProperty("phraseList", out _));
	}

	// --- Response parsing ---

	[Fact]
	public async Task TheTranscriptIsTheTextOfTheCombinedPhrases()
	{
		var (service, _, _, _) = CreateService(_ => Transcript("Hello, world."));

		string text = await WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None));

		Assert.Equal("Hello, world.", text);
	}

	[Theory]
	[InlineData("""{"combinedPhrases":[{"text":"One."},{"text":"Two."}]}""", "One. Two.")]
	[InlineData("""{"combinedPhrases":[]}""", "(no transcript available)")]
	[InlineData("""{"durationMilliseconds":0}""", "(no transcript available)")]
	[InlineData("""{"combinedPhrases":[{"text":"   "}]}""", "(no transcript available)")]
	[InlineData("", "(no transcript available)")]
	public void TheTranscriptIsReadFromWhateverCombinedPhrasesHolds(string body, string expected)
	{
		Assert.Equal(expected, MicrosoftSpeechToTextService.ReadTranscript(body));
	}

	[Fact]
	public async Task ABlankEndpointIsReportedWithoutCallingTheService()
	{
		var (service, handler, _, _) = CreateService(" ", null, _ => Transcript("hello"));

		var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
			WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None)));

		Assert.Contains("endpoint", ex.Message);
		Assert.Empty(handler.Requests);
	}

	[Theory]
	// The address every new service definition starts with: sending to it would hand the
	// Azure key to OpenAI's server.
	[InlineData("https://api.openai.com/", "OpenAI")]
	[InlineData("https://API.OpenAI.com/v1", "OpenAI")]
	// Plain http would send the key unencrypted.
	[InlineData("http://myresource.cognitiveservices.azure.com", "https://")]
	// No scheme at all: used to surface as a raw "Invalid URI" error.
	[InlineData("myresource.cognitiveservices.azure.com", "not a web address")]
	[InlineData("ftp://myresource.cognitiveservices.azure.com", "not a web address")]
	public async Task AnEndpointTheKeyMustNotGoToIsRefusedWithoutCallingTheService(string endpoint, string expected)
	{
		var (service, handler, _, _) = CreateService(endpoint, null, _ => Transcript("hello"));

		var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
			WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None)));

		Assert.Contains(expected, ex.Message);
		Assert.Contains("Base domain", ex.Message);
		Assert.DoesNotContain(Key, ex.Message);
		Assert.Empty(handler.Requests);
	}

	[Fact]
	public void AnHttpsAzureEndpointHasNoProblem()
	{
		Assert.Null(MicrosoftSpeechToTextService.EndpointProblem(Endpoint));
	}

	// --- Retries ---

	[Theory]
	[InlineData(HttpStatusCode.TooManyRequests, "TooManyRequests")]
	[InlineData(HttpStatusCode.ServiceUnavailable, "ServiceUnavailable")]
	[InlineData(HttpStatusCode.InternalServerError, "InternalServerError")]
	public async Task ARateLimitOrServerFailureIsRetriedWithAttemptBeeps(HttpStatusCode status, string code)
	{
		var (service, handler, _, announced) = CreateService(
			_ => Error(status, code),
			_ => Error(status, code),
			_ => Transcript("the recovered transcript"));

		string text = await WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None));

		Assert.Equal("the recovered transcript", text);
		Assert.Equal(3, handler.Requests.Count);
		Assert.Equal([1, 2, 3], announced);
		Assert.Equal([2, 3], announced.Where(RetryBeepPolicy.ShouldBeep));
	}

	[Fact]
	public async Task ADroppedConnectionIsRetried()
	{
		var (service, handler, _, _) = CreateService(
			_ => throw new HttpRequestException("connection reset"),
			_ => Transcript("the recovered transcript"));

		string text = await WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None));

		Assert.Equal("the recovered transcript", text);
		Assert.Equal(2, handler.Requests.Count);
	}

	[Fact]
	public async Task AServerFailureGivesUpAfterThreeRetriesWithGrowingDeadlines()
	{
		var (service, handler, clock, _) = CreateService(
			_ => Error(HttpStatusCode.ServiceUnavailable, "ServiceUnavailable"));

		var ex = await Assert.ThrowsAsync<MicrosoftTranscriptionException>(() =>
			WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None)));

		Assert.Equal(503, ex.StatusCode);
		Assert.Equal(4, handler.Requests.Count);
		Assert.Equal([10d, 20d, 30d, 40d], clock.DeadlineSeconds);
		Assert.Equal([500d, 1000d, 1500d], clock.BackoffMilliseconds);
	}

	[Fact]
	public async Task ARetryAfterHeaderSetsTheWait()
	{
		var (service, _, clock, _) = CreateService(
			_ => Error(HttpStatusCode.TooManyRequests, "TooManyRequests", retryAfter: "7"),
			_ => Transcript("hello"));

		await WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None));

		Assert.Equal([7000d], clock.BackoffMilliseconds);
	}

	[Fact]
	public async Task ARejectedKeyFailsAtOnceNamingTheKey()
	{
		var (service, handler, _, announced) = CreateService(
			_ => Error(HttpStatusCode.Unauthorized, "401", "Access denied due to invalid subscription key or wrong API endpoint."));

		var ex = await Assert.ThrowsAsync<MicrosoftTranscriptionException>(() =>
			WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None)));

		Assert.Single(handler.Requests);
		Assert.Equal([1], announced);
		Assert.Equal(401, ex.StatusCode);
		Assert.Contains("rejected the API key", ex.Message);
		Assert.Contains("HTTP 401", ex.Message);
		Assert.DoesNotContain(Key, ex.Message);
	}

	[Fact]
	public async Task ABadRequestFailsAtOnceNamingTheCause()
	{
		var (service, handler, _, _) = CreateService(
			_ => Error(HttpStatusCode.BadRequest, "InvalidArgument", "Audio format is not supported."));

		var ex = await Assert.ThrowsAsync<MicrosoftTranscriptionException>(() =>
			WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None)));

		Assert.Single(handler.Requests);
		Assert.Equal(400, ex.StatusCode);
		Assert.Equal("InvalidArgument", ex.ErrorCode);
		Assert.Contains("audio format", ex.Message);
		Assert.Contains("Audio format is not supported.", ex.Message);
	}

	[Fact]
	public async Task AWrongEndpointFailsAtOnceNamingTheEndpoint()
	{
		// A gateway's 404 need not carry the JSON error shape; the status alone decides.
		var (service, handler, _, _) = CreateService(
			_ => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("<html>Not found</html>") });

		var ex = await Assert.ThrowsAsync<MicrosoftTranscriptionException>(() =>
			WithAudio(path => service.ConvertAudioToText("", path, CancellationToken.None)));

		Assert.Single(handler.Requests);
		Assert.Null(ex.ErrorCode);
		Assert.Contains("endpoint", ex.Message);
	}

	/// <summary>
	/// Answers each call from a script and writes down what was sent. The last entry stands
	/// in for every call past the end of the script. The parts are read while the request is
	/// still alive, because HttpClient disposes the content once the call returns.
	/// </summary>
	private sealed class FakeHandler(Func<int, HttpResponseMessage>[] replies) : HttpMessageHandler
	{
		private readonly List<SentRequest> _requests = [];

		internal IReadOnlyList<SentRequest> Requests => _requests;

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			var parts = new Dictionary<string, SentPart>();
			if (request.Content is MultipartFormDataContent multipart)
			{
				foreach (var part in multipart)
				{
					var disposition = part.Headers.ContentDisposition!;
					byte[] bytes = await part.ReadAsByteArrayAsync(cancellationToken);
					parts[disposition.Name!.Trim('"')] = new SentPart(
						bytes,
						System.Text.Encoding.UTF8.GetString(bytes),
						disposition.FileName?.Trim('"'),
						part.Headers.ContentType?.MediaType);
				}
			}

			_requests.Add(new SentRequest(
				request.Method,
				request.RequestUri!.ToString(),
				request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var keys) ? keys.Single() : null,
				request.Content?.Headers.ContentType?.MediaType,
				parts));

			int call = _requests.Count;
			return replies[Math.Min(call, replies.Length) - 1](call);
		}
	}

	internal sealed record SentRequest(HttpMethod Method, string Uri, string? SubscriptionKey, string? ContentType, Dictionary<string, SentPart> Parts);

	internal sealed record SentPart(byte[] Bytes, string Text, string? FileName, string? ContentType);
}
