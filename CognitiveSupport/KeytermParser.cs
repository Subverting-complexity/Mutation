using System.Text.RegularExpressions;

namespace CognitiveSupport;

/// <summary>
/// Reads the list of key terms out of a speech service's prompt.
/// <para>
/// Shared by every provider that takes a list of terms rather than free text — Deepgram
/// sends them as keyterms, Microsoft as a phrase list — so one prompt means the same
/// thing whichever service the user picks.
/// </para>
/// <para>
/// A line beginning <c>keyterms:</c> wins: only that line is read, and the rest of the
/// prompt is ignored, so prompts written that way keep working. Without one, the whole
/// prompt is the list (issue #465) — these providers ignore free text anyway, and a prompt
/// holding just "Adrienne, Kobus, Mutation" used to send nothing at all.
/// </para>
/// <para>
/// Either way a list runs to the end of its line, with one optional full stop allowed to
/// close it. It used to stop at the first period anywhere, which meant "keyterms: Dr. Bosch,
/// Mutation." yielded the single term "Dr" — and keyterms exist precisely to help with names
/// and jargon, the text most likely to contain an abbreviation period. A prompt with no
/// closing period dropped every term instead (issue #245).
/// </para>
/// </summary>
internal static class KeytermParser
{
	private static readonly string[] LineBreaks = { "\r\n", "\n", "\r" };

	// The line ends at any line-break character, not at `$`. WinUI text boxes store a line
	// break as a bare `\r`, and Multiline `$` only matches before `\n`, so a `$`-based match
	// ran on past a bare `\r` and swallowed every line after the keyterms: line.
	private static readonly Regex KeytermsLine = new(
		@"(?<=\bkeyterms:[ \t]*)[^\r\n]*?(?=\.?[ \t]*(?:[\r\n]|\z))",
		RegexOptions.IgnoreCase);

	/// <summary>True when the prompt has a line labelled <c>keyterms:</c>, which <see cref="Parse"/> then reads alone.</summary>
	internal static bool HasKeytermsLine(string? speechToTextPrompt) =>
		KeytermsLine.IsMatch(speechToTextPrompt ?? string.Empty);

	internal static List<string> Parse(string? speechToTextPrompt)
	{
		speechToTextPrompt ??= string.Empty;

		Match match = KeytermsLine.Match(speechToTextPrompt);
		if (match.Success)
			return SplitTerms(match.Value);

		return speechToTextPrompt
			.Split(LineBreaks, StringSplitOptions.None)
			.SelectMany(line => SplitTerms(WithoutClosingFullStop(line)))
			.ToList();
	}

	private static List<string> SplitTerms(string list) =>
		list.Split(",", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

	// Only the full stop that ends the line goes: "Dr. Bosch" inside the line keeps its dot.
	private static string WithoutClosingFullStop(string line)
	{
		string trimmed = line.TrimEnd();
		return trimmed.EndsWith('.') ? trimmed[..^1] : trimmed;
	}
}
