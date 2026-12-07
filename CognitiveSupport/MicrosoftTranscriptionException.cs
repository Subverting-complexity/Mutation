using System.Net;
using System.Text.Json;

namespace CognitiveSupport;

/// <summary>
/// A failure the Azure Speech fast transcription service answered with: an HTTP status that
/// was not a success, with whatever error code its JSON body carried and the
/// <c>Retry-After</c> header, if it sent one.
/// <para>
/// The service is reached by raw HTTP (the official SDK cannot name the MAI-Transcribe
/// model), so there is no SDK exception to lean on. This one carries just what
/// <see cref="MicrosoftTranscriptionFailure"/> decides on and what <see cref="RetryAfterHint"/>
/// reads, and a message that names the cause in words the user can act on. The message
/// never carries the key.
/// </para>
/// </summary>
public sealed class MicrosoftTranscriptionException : Exception
{
	/// <summary>The HTTP status the service answered with.</summary>
	public int StatusCode { get; }

	/// <summary>
	/// The error code from the body, <c>error.innererror.code</c> when present and
	/// <c>error.code</c> otherwise; null when the body was not the JSON error shape.
	/// </summary>
	public string? ErrorCode { get; }

	/// <summary>The raw <c>Retry-After</c> header value, or null when none was sent.</summary>
	public string? RetryAfter { get; }

	public MicrosoftTranscriptionException(int statusCode, string? errorCode, string? serviceMessage, string? retryAfter)
		: base(Describe(statusCode, errorCode, serviceMessage))
	{
		StatusCode = statusCode;
		ErrorCode = errorCode;
		RetryAfter = retryAfter;
	}

	/// <summary>
	/// Builds the exception from a failed response. Reads the body as
	/// <c>{"error":{"code":…,"message":…,"innererror":{"code":…}}}</c> — the shape Azure AI
	/// services use — and copes with anything else (an HTML gateway page, an empty body) by
	/// leaving the code and service message out. Classification leans on the status first, so
	/// an unexpected body never changes whether the failure is retried.
	/// </summary>
	internal static MicrosoftTranscriptionException FromResponse(HttpStatusCode status, string? body, string? retryAfter)
	{
		var (code, message) = ReadErrorBody(body);
		return new MicrosoftTranscriptionException((int)status, code, message, retryAfter);
	}

	internal static (string? Code, string? Message) ReadErrorBody(string? body)
	{
		if (string.IsNullOrWhiteSpace(body))
			return (null, null);

		try
		{
			using var document = JsonDocument.Parse(body);
			if (document.RootElement.ValueKind != JsonValueKind.Object
				|| !document.RootElement.TryGetProperty("error", out var error)
				|| error.ValueKind != JsonValueKind.Object)
				return (null, null);

			string? code = StringOf(error, "code");
			string? message = StringOf(error, "message");
			if (error.TryGetProperty("innererror", out var inner) && inner.ValueKind == JsonValueKind.Object)
				code = StringOf(inner, "code") ?? code;

			return (code, message);
		}
		catch (JsonException)
		{
			return (null, null);
		}
	}

	private static string? StringOf(JsonElement element, string name) =>
		element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;

	private static string Describe(int statusCode, string? errorCode, string? serviceMessage)
	{
		string cause = statusCode switch
		{
			400 => "Microsoft could not use the request. The audio format may not be supported, or the model name may be wrong. Check the model ID on the speech service",
			401 or 403 => "Microsoft rejected the API key. Check the Microsoft key on the API keys page, and check that the endpoint belongs to the same Azure resource as the key",
			404 => "Microsoft did not find the transcription service at that address. Check the endpoint on the speech service, and check that the resource is in a region that offers MAI-Transcribe",
			408 => "Microsoft timed out waiting for the request",
			413 => "Microsoft refused the audio because the file is too large or too long",
			429 => "Microsoft is limiting the rate of requests",
			>= 500 and <= 599 => "The Microsoft transcription service failed",
			_ => "Microsoft transcription failed",
		};

		string detail = string.IsNullOrWhiteSpace(errorCode) ? $"HTTP {statusCode}" : $"HTTP {statusCode}, {errorCode}";
		string text = $"{cause} ({detail}).";
		if (!string.IsNullOrWhiteSpace(serviceMessage))
			text += $" Microsoft said: {serviceMessage.Trim()}";
		return text;
	}
}
