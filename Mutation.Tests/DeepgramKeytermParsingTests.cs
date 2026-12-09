using CognitiveSupport;

namespace Mutation.Tests;

// Keyterms are how the user teaches Deepgram the names and jargon it would otherwise get
// wrong — which is exactly the text most likely to contain an abbreviation period. The
// parser used to stop at the first period anywhere in the prompt, so "Dr. Bosch" reduced
// the whole list to "Dr", and a prompt with no closing period lost every term (issue #245).
// A prompt with no keyterms: line is now the list itself (issue #465).
public class DeepgramKeytermParsingTests
{
	[Fact]
	public void AbbreviationPeriod_DoesNotTruncateTheList()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("keyterms: Dr. Bosch, Mutation, WinUI.");

		Assert.Equal(new[] { "Dr. Bosch", "Mutation", "WinUI" }, keyterms);
	}

	[Fact]
	public void NoClosingPeriod_StillReadsTheList()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("keyterms: Mutation, WinUI");

		Assert.Equal(new[] { "Mutation", "WinUI" }, keyterms);
	}

	[Fact]
	public void ClosingPeriod_IsNotPartOfTheLastTerm()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("keyterms: Mutation, WinUI.");

		Assert.Equal(new[] { "Mutation", "WinUI" }, keyterms);
	}

	[Fact]
	public void TrailingSpacesAfterTheClosingPeriod_AreIgnored()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("keyterms: Mutation, WinUI.   ");

		Assert.Equal(new[] { "Mutation", "WinUI" }, keyterms);
	}

	// The list belongs to its own line, so prose on the lines around it is not swept in.
	[Fact]
	public void ListEndsAtTheEndOfItsLine()
	{
		string prompt = string.Join(Environment.NewLine, new[]
		{
			"Transcribe carefully.",
			"keyterms: Dr. Bosch, Deepgram.",
			"Ignore background noise.",
		});

		var keyterms = DeepgramSpeechToTextService.ParseKeyterms(prompt);

		Assert.Equal(new[] { "Dr. Bosch", "Deepgram" }, keyterms);
	}

	[Fact]
	public void LabelIsMatchedRegardlessOfCase()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("KEYTERMS: Mutation");

		Assert.Equal(new[] { "Mutation" }, keyterms);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("\r\n\n")]
	[InlineData(" , ,. ")]
	[InlineData(null)]
	public void EmptyPrompt_YieldsNoTerms(string? prompt)
	{
		Assert.Empty(DeepgramSpeechToTextService.ParseKeyterms(prompt!));
	}

	[Fact]
	public void LabelWithNothingAfterIt_YieldsNoTerms()
	{
		Assert.Empty(DeepgramSpeechToTextService.ParseKeyterms("Hello there, Kobus.\nkeyterms:"));
	}

	// --- No keyterms: line: the whole prompt is the list (issue #465) ---

	[Fact]
	public void PlainCommaList_IsReadAsTheList()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("Adrienne, Kobus, Mutation");

		Assert.Equal(new[] { "Adrienne", "Kobus", "Mutation" }, keyterms);
	}

	[Theory]
	[InlineData("\r\n")]
	[InlineData("\n")]
	[InlineData("\r")]
	public void ListOverSeveralLines_IsSplitAtLineBreaksToo(string lineBreak)
	{
		string prompt = string.Join(lineBreak, new[] { "Adrienne, Kobus", "Mutation", "", "  WinUI ,Deepgram  " });

		var keyterms = DeepgramSpeechToTextService.ParseKeyterms(prompt);

		Assert.Equal(new[] { "Adrienne", "Kobus", "Mutation", "WinUI", "Deepgram" }, keyterms);
	}

	// WinUI text boxes store a line break as a bare \r; the keyterms: line must still end there.
	[Theory]
	[InlineData("\r")]
	[InlineData("\n")]
	[InlineData("\r\n")]
	public void KeytermsLine_EndsAtItsLineBreak(string lineBreak)
	{
		string prompt = $"Transcribe carefully.{lineBreak}keyterms: Kobus, Piro.{lineBreak}Thanks.";

		var keyterms = DeepgramSpeechToTextService.ParseKeyterms(prompt);

		Assert.Equal(new[] { "Kobus", "Piro" }, keyterms);
	}

	[Fact]
	public void PlainList_FullStopAtTheEndOfEachLineIsDropped()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("Dr. Bosch, Mutation.\r\nWinUI.  \nKestrel Nine");

		Assert.Equal(new[] { "Dr. Bosch", "Mutation", "WinUI", "Kestrel Nine" }, keyterms);
	}

	[Fact]
	public void PlainList_EmptyEntriesAndSurroundingSpace_AreDropped()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("  Mutation ,, WinUI , ");

		Assert.Equal(new[] { "Mutation", "WinUI" }, keyterms);
	}

	// A sentence left in the prompt is sent as terms now; the guide tells the user to remove it.
	[Fact]
	public void PlainProse_IsSentAsTerms()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("Transcribe this recording accurately.");

		Assert.Equal(new[] { "Transcribe this recording accurately" }, keyterms);
	}

	// With a keyterms: line present, today's behaviour holds: only that line counts.
	[Fact]
	public void LabelledLine_StillWinsOverTheRestOfThePrompt()
	{
		string prompt = "Adrienne, Kobus\r\nDeepgram Keyterms: Mutation, WinUI.\r\nPiro";

		var keyterms = DeepgramSpeechToTextService.ParseKeyterms(prompt);

		Assert.Equal(new[] { "Mutation", "WinUI" }, keyterms);
	}

	[Fact]
	public void EmptyEntriesAndSurroundingSpace_AreDropped()
	{
		var keyterms = DeepgramSpeechToTextService.ParseKeyterms("keyterms:  Mutation ,, WinUI ,");

		Assert.Equal(new[] { "Mutation", "WinUI" }, keyterms);
	}
}
