namespace CognitiveSupport;

/// <summary>
/// Whether a failure the Azure Speech fast transcription service answered with is worth
/// another attempt.
/// <para>
/// Kept as a pure failure-in, answer-out unit, like <see cref="DeepgramFailure"/>, so the
/// decision is tested directly instead of only by a live rate limit.
/// </para>
/// </summary>
internal static class MicrosoftTranscriptionFailure
{
	/// <summary>
	/// The error codes Azure uses for a failure that passes with time, matched without
	/// regard to case.
	/// </summary>
	private static readonly HashSet<string> TransientCodes = new(StringComparer.OrdinalIgnoreCase)
	{
		"TooManyRequests",
		"QuotaViolation",
		"ServiceUnavailable",
		"InternalServerError",
	};

	/// <summary>
	/// True for a rate limit (429), a request timeout (408), a server failure (5xx), or a
	/// body that names a transient code whatever the status. False for every other client
	/// error — a rejected key, a bad request, an unsupported format, an over-length file —
	/// which would fail the same way on every attempt and only make the user wait out the
	/// ladder to hear what was known on the first try.
	/// <para>
	/// Unlike Deepgram's list of what to give up on, this decides on the HTTP status, which
	/// a raw HTTP call always has. An unexpected status outside the 4xx range is retried, so
	/// a recording is not lost to a code nobody anticipated.
	/// </para>
	/// </summary>
	public static bool IsWorthAnotherAttempt(MicrosoftTranscriptionException failure)
	{
		if (failure is null)
			return false;

		if (failure.ErrorCode is not null && TransientCodes.Contains(failure.ErrorCode))
			return true;

		return failure.StatusCode switch
		{
			408 or 429 => true,
			>= 400 and <= 499 => false,
			_ => true,
		};
	}
}
