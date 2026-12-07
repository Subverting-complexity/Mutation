using CognitiveSupport.Extensions;
using Polly;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CognitiveSupport;

/// <summary>
/// Transcribes through Microsoft's MAI-Transcribe models, reached by the Azure Speech fast
/// transcription REST API with enhanced mode switched on.
/// <para>
/// Raw HTTP rather than the <c>Azure.AI.Speech.Transcription</c> package, because that
/// package has no way to name the model, and naming the model is the whole point.
/// </para>
/// </summary>
public class MicrosoftSpeechToTextService : ISpeechToTextService
{
	/// <summary>The model used when the service definition names none.</summary>
	public const string DefaultModelId = "MAI-Transcribe-2.5";

	/// <summary>The REST API version the request shape below was written against.</summary>
	internal const string ApiVersion = "2025-10-15";

	internal const string NoTranscript = "(no transcript available)";

	public string ServiceName { get; init; }

	// Holds no call state, so one pipeline serves every transcription, concurrent or not.
	private readonly ResiliencePipeline _retryPipeline;

	private readonly HttpClient _httpClient;
	private readonly string _endpoint;
	private readonly string _apiKey;
	private readonly string _modelId;
	private readonly int _timeoutSeconds;
	private readonly TimeProvider _timeProvider;
	private readonly Action<int> _announceAttempt;

	/// <param name="httpClient">
	/// The client requests go through. Its own timeout should be infinite: this service
	/// gives each attempt its own deadline, which grows with each retry, and a shorter
	/// client-wide timeout would cut the later attempts off early.
	/// </param>
	/// <param name="endpoint">
	/// The Azure resource endpoint, for example <c>https://myresource.cognitiveservices.azure.com</c>.
	/// Blank is accepted here and reported when a transcription is asked for, so a service
	/// definition still being filled in does not stop the app from starting.
	/// </param>
	/// <param name="modelId">The MAI-Transcribe model to name; blank means <see cref="DefaultModelId"/>.</param>
	/// <param name="timeProvider">Test seam only; null in production. See <see cref="DeepgramSpeechToTextService"/>.</param>
	/// <param name="announceAttempt">Test seam only; null in production, where it beeps.</param>
	public MicrosoftSpeechToTextService(
		string serviceName,
		HttpClient httpClient,
		string? endpoint,
		string apiKey,
		string? modelId,
		int timeoutSeconds = 10,
		TimeProvider? timeProvider = null,
		Action<int>? announceAttempt = null)
	{
		ServiceName = serviceName;
		_httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
		_endpoint = (endpoint ?? string.Empty).Trim().TrimEnd('/');
		_apiKey = apiKey ?? throw new ArgumentNullException(nameof(apiKey));
		_modelId = string.IsNullOrWhiteSpace(modelId) ? DefaultModelId : modelId.Trim();
		_timeoutSeconds = timeoutSeconds > 0 ? timeoutSeconds : 10;
		_timeProvider = timeProvider ?? TimeProvider.System;
		_announceAttempt = announceAttempt ?? (attempt => this.Beep(attempt));
		_retryPipeline = TransientRetry.Pipeline(
			retryCount: 3,
			TransientRetry.Transient()
				.Handle<MicrosoftTranscriptionException>(MicrosoftTranscriptionFailure.IsWorthAnotherAttempt),
			timeProvider);
	}

	public async Task<string> ConvertAudioToText(
		string speechToTextPrompt,
		string audioffilePath,
		CancellationToken overallCancellationToken,
		int? timeoutSeconds = null)
	{
		if (string.IsNullOrEmpty(audioffilePath))
			throw new ArgumentException($"'{nameof(audioffilePath)}' cannot be null or empty.", nameof(audioffilePath));

		if (_endpoint.Length == 0)
			throw new InvalidOperationException(
				$"The Microsoft speech service '{ServiceName}' has no endpoint. Enter the Azure resource endpoint, for example https://myresource.cognitiveservices.azure.com, in the service's Base domain setting.");

		Uri requestUri = TranscribeUri(_endpoint);
		string definition = BuildDefinition(_modelId, KeytermParser.Parse(speechToTextPrompt));
		string fileName = Path.GetFileName(audioffilePath);
		byte[] audioBytes = await File.ReadAllBytesAsync(audioffilePath, overallCancellationToken).ConfigureAwait(false);

		return await _retryPipeline.ExecuteWithAttemptAsync(async (attempt, overallToken) =>
		{
			int baseTimeout = timeoutSeconds ?? _timeoutSeconds;
			// Linear growth of each attempt's deadline, as for Deepgram: a slow cold start
			// gets more room each time instead of the same too-short window again.
			int timeout = baseTimeout * attempt;
			using var thisTryCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeout), _timeProvider);
			using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(overallToken, thisTryCts.Token);

			_announceAttempt(attempt);

			return await Transcribe(requestUri, definition, fileName, audioBytes, linkedCts.Token).ConfigureAwait(false);
		}, overallCancellationToken).ConfigureAwait(false);
	}

	internal static Uri TranscribeUri(string endpoint) =>
		new($"{endpoint}/speechtotext/transcriptions:transcribe?api-version={ApiVersion}");

	/// <summary>
	/// The <c>definition</c> part: enhanced mode naming the model, and the keyterms as a
	/// phrase list when there are any. No <c>locales</c>, so the model detects the language
	/// itself, and nothing else from the prompt, because the model takes no free text.
	/// </summary>
	internal static string BuildDefinition(string modelId, IReadOnlyList<string> phrases)
	{
		var definition = new JsonObject
		{
			["enhancedMode"] = new JsonObject
			{
				["enabled"] = true,
				["model"] = modelId,
			},
		};

		if (phrases.Count > 0)
		{
			var list = new JsonArray();
			foreach (string phrase in phrases)
				list.Add(phrase);
			definition["phraseList"] = new JsonObject { ["phrases"] = list };
		}

		return definition.ToJsonString();
	}

	private async Task<string> Transcribe(Uri requestUri, string definition, string fileName, byte[] audioBytes, CancellationToken cancellationToken)
	{
		// A fresh request and body for every attempt: HttpClient will not send the same
		// request message twice.
		using var request = new HttpRequestMessage(HttpMethod.Post, requestUri);
		request.Headers.Add("Ocp-Apim-Subscription-Key", _apiKey);

		var audio = new ByteArrayContent(audioBytes);
		audio.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
		var content = new MultipartFormDataContent
		{
			{ audio, "audio", fileName },
			{ new StringContent(definition, Encoding.UTF8, "application/json"), "definition" },
		};
		request.Content = content;

		using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
		string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

		if (!response.IsSuccessStatusCode)
		{
			string? retryAfter = response.Headers.TryGetValues("Retry-After", out var values)
				? values.FirstOrDefault()
				: null;
			throw MicrosoftTranscriptionException.FromResponse(response.StatusCode, body, retryAfter);
		}

		return ReadTranscript(body);
	}

	/// <summary>
	/// The text of every entry in <c>combinedPhrases</c>, joined with a space. Normally there
	/// is one entry; with no speech there may be none.
	/// </summary>
	internal static string ReadTranscript(string? body)
	{
		if (string.IsNullOrWhiteSpace(body))
			return NoTranscript;

		using var document = JsonDocument.Parse(body);
		if (document.RootElement.ValueKind != JsonValueKind.Object
			|| !document.RootElement.TryGetProperty("combinedPhrases", out var phrases)
			|| phrases.ValueKind != JsonValueKind.Array)
			return NoTranscript;

		var texts = phrases.EnumerateArray()
			.Where(p => p.ValueKind == JsonValueKind.Object
				&& p.TryGetProperty("text", out var t)
				&& t.ValueKind == JsonValueKind.String)
			.Select(p => p.GetProperty("text").GetString()!.Trim())
			.Where(t => t.Length > 0)
			.ToList();

		return texts.Count == 0 ? NoTranscript : string.Join(" ", texts);
	}
}
