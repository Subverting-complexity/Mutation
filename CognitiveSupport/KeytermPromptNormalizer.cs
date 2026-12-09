using System;
using System.Collections.Generic;
using System.Linq;

namespace CognitiveSupport;

/// <summary>
/// Brings the prompts of Deepgram and Microsoft services into the plain-list form at startup
/// (issue #465). These providers read the prompt as a list of key terms and ignore free text,
/// so the rewrite never changes what reaches the service — it only stops the settings from
/// showing text that does nothing.
/// </summary>
public static class KeytermPromptNormalizer
{
	/// <summary>True for the providers that read the prompt as a list of key terms.</summary>
	public static bool TakesKeyterms(SpeechToTextProviders provider) =>
		provider is SpeechToTextProviders.Deepgram or SpeechToTextProviders.Microsoft;

	/// <summary>
	/// Rewrites each Deepgram or Microsoft prompt that has a <c>keyterms:</c> line into just
	/// that line's terms, as <c>a, b, c</c>, and empties one that still holds the OpenAI
	/// default prompt. Every other prompt, and every other provider, is left alone. Safe to
	/// run on every load: a rewritten prompt has no label left, so a second run changes
	/// nothing. Returns true when anything changed, so the caller knows to save.
	/// </summary>
	/// <param name="openAiDefaultPrompt">The sentence a new service starts with. Before this
	/// story it sent nothing to these providers; read as a list it would send junk terms.</param>
	public static bool Normalize(IEnumerable<SpeechToTextServiceSettings?> services, string openAiDefaultPrompt)
	{
		ArgumentNullException.ThrowIfNull(services);

		bool changed = false;
		foreach (var service in services)
		{
			if (service is null || !TakesKeyterms(service.Provider))
				continue;

			string? rewritten = Rewritten(service.SpeechToTextPrompt, openAiDefaultPrompt);
			if (rewritten is not null && !string.Equals(rewritten, service.SpeechToTextPrompt, StringComparison.Ordinal))
			{
				service.SpeechToTextPrompt = rewritten;
				changed = true;
			}
		}
		return changed;
	}

	// Null means "leave this prompt as it is".
	private static string? Rewritten(string? prompt, string openAiDefaultPrompt)
	{
		if (prompt is null)
			return null;
		if (string.Equals(prompt.Trim(), openAiDefaultPrompt, StringComparison.Ordinal))
			return string.Empty;
		if (!KeytermParser.HasKeytermsLine(prompt))
			return null;

		// The parser's own output, so the new prompt sends exactly the terms the old one did.
		List<string> terms = KeytermParser.Parse(prompt);
		string joined = string.Join(", ", terms);

		// A plain list drops one full stop at the end of the line, so a last term that ends
		// in its own full stop ("Inc.") needs a second one to survive the rewrite.
		if (joined.EndsWith('.'))
			joined += ".";

		// A one-way rewrite that the user never sees: if it would not send the same terms,
		// keep the prompt as it is rather than change what reaches the service.
		return KeytermParser.Parse(joined).SequenceEqual(terms, StringComparer.Ordinal) ? joined : null;
	}
}
