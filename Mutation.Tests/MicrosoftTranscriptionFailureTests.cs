using CognitiveSupport;

namespace Mutation.Tests;

/// <summary>
/// Issue #460: which failures the Azure Speech fast transcription service answers with are
/// worth another attempt. Rate limits and server failures are; a rejected key, a bad
/// request, an unsupported format and an over-length file are not.
/// </summary>
public class MicrosoftTranscriptionFailureTests
{
	private static MicrosoftTranscriptionException Failure(int status, string? code = null, string? retryAfter = null) =>
		new(status, code, null, retryAfter);

	[Theory]
	[InlineData(429)]
	[InlineData(408)]
	[InlineData(500)]
	[InlineData(502)]
	[InlineData(503)]
	[InlineData(504)]
	public void RateLimitsAndServerFailuresAreRetried(int status)
	{
		Assert.True(MicrosoftTranscriptionFailure.IsWorthAnotherAttempt(Failure(status)));
	}

	[Theory]
	[InlineData(400)]
	[InlineData(401)]
	[InlineData(403)]
	[InlineData(404)]
	[InlineData(413)]
	[InlineData(415)]
	[InlineData(422)]
	public void ClientErrorsAreNotRetried(int status)
	{
		Assert.False(MicrosoftTranscriptionFailure.IsWorthAnotherAttempt(Failure(status)));
	}

	[Theory]
	[InlineData("TooManyRequests")]
	[InlineData("QuotaViolation")]
	[InlineData("ServiceUnavailable")]
	[InlineData("InternalServerError")]
	[InlineData("toomanyrequests")]
	public void ATransientErrorCodeIsRetriedWhateverTheStatus(string code)
	{
		// Azure has answered a quota breach with a 403 carrying QuotaViolation; the code is
		// the better witness there.
		Assert.True(MicrosoftTranscriptionFailure.IsWorthAnotherAttempt(Failure(403, code)));
	}

	[Fact]
	public void APermanentErrorCodeDoesNotMakeAClientErrorRetryable()
	{
		Assert.False(MicrosoftTranscriptionFailure.IsWorthAnotherAttempt(Failure(400, "InvalidArgument")));
	}

	[Fact]
	public void TheInnerErrorCodeIsPreferredWhenPresent()
	{
		var (code, message) = MicrosoftTranscriptionException.ReadErrorBody(
			"""{"error":{"code":"InvalidRequest","message":"bad","innererror":{"code":"QuotaViolation","message":"inner"}}}""");

		Assert.Equal("QuotaViolation", code);
		Assert.Equal("bad", message);
	}

	[Theory]
	[InlineData("")]
	[InlineData("<html>Bad gateway</html>")]
	[InlineData("""{"message":"no error object"}""")]
	[InlineData("""[1,2,3]""")]
	public void ABodyOfAnyOtherShapeYieldsNoCode(string body)
	{
		var (code, message) = MicrosoftTranscriptionException.ReadErrorBody(body);

		Assert.Null(code);
		Assert.Null(message);
	}

	[Theory]
	[InlineData(401, "rejected the API key")]
	[InlineData(403, "rejected the API key")]
	[InlineData(400, "could not use the request")]
	[InlineData(404, "endpoint")]
	[InlineData(413, "too large or too long")]
	[InlineData(429, "limiting the rate")]
	[InlineData(503, "service failed")]
	public void TheMessageNamesTheCause(int status, string expected)
	{
		var ex = Failure(status, "SomeCode");

		Assert.Contains(expected, ex.Message);
		Assert.Contains($"HTTP {status}, SomeCode", ex.Message);
	}
}
