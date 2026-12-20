using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// Reads the JSON object out of an AI model's reply (issue #478).
/// <para>
/// The voice settings command asks for nothing but a JSON object, and most replies are just
/// that. Some models still wrap it in a Markdown code fence or put a sentence before it, even
/// when told not to. Refusing those would make the command fail for no good reason, so the
/// text from the first opening brace to the last closing brace is tried as well. Anything
/// that still does not parse as one JSON object is not valid, and the caller asks once more.
/// </para>
/// </summary>
internal static class ModelReplyJson
{
	public static bool TryParseObject(string? reply, out JObject result)
	{
		result = new JObject();
		if (string.IsNullOrWhiteSpace(reply))
			return false;

		string text = reply.Trim();
		if (TryParse(text, out result))
			return true;

		int start = text.IndexOf('{');
		int end = text.LastIndexOf('}');
		if (start < 0 || end <= start)
			return false;

		return TryParse(text[start..(end + 1)], out result);
	}

	private static bool TryParse(string text, out JObject result)
	{
		try
		{
			// Only an object will do: the command reads named members from it.
			if (JToken.Parse(text) is JObject parsed)
			{
				result = parsed;
				return true;
			}
		}
		catch (JsonReaderException)
		{
		}

		result = new JObject();
		return false;
	}
}
