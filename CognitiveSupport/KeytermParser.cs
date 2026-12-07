using System.Text.RegularExpressions;

namespace CognitiveSupport;

/// <summary>
/// Reads the comma-separated keyterms out of a prompt line beginning <c>keyterms:</c>.
/// <para>
/// Shared by every provider that takes a list of terms rather than free text — Deepgram
/// sends them as keyterms, Microsoft as a phrase list — so one prompt line means the same
/// thing whichever service the user picks.
/// </para>
/// <para>
/// The list runs to the end of its line, with one optional full stop allowed to close it.
/// It used to stop at the first period anywhere, which meant "keyterms: Dr. Bosch, Mutation."
/// yielded the single term "Dr" — and keyterms exist precisely to help with names and jargon,
/// the text most likely to contain an abbreviation period. A prompt with no closing period
/// dropped every term instead (issue #245).
/// </para>
/// </summary>
internal static class KeytermParser
{
	internal static List<string> Parse(string? speechToTextPrompt)
	{
		speechToTextPrompt ??= string.Empty;

		// Multiline `$` matches before the `\n` of a CRLF, so the `\r` has to be spelled out
		// or the lazy match swallows it — and with it the closing period it was meant to trim.
		string pattern = @"(?<=\bkeyterms:[ \t]*).*?(?=\.?[ \t]*\r?$)";
		Match match = Regex.Match(speechToTextPrompt, pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
		if (!match.Success)
			return new List<string>();

		return match.Value.Trim()
			.Split(",", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
			.ToList();
	}
}
