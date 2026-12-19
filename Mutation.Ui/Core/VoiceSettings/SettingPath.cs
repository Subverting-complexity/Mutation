using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>One step of a <see cref="SettingPath"/>: a property name, and an index when the property is a list.</summary>
internal readonly record struct SettingPathSegment(string Property, int? Index);

/// <summary>
/// The full nested name of a setting in <c>Mutation.json</c>, for example
/// <c>TextToSpeechSettings.Rate</c> or <c>SpeechToTextSettings.Services[1].ModelId</c>
/// (issue #476). A list item is named by its index.
/// </summary>
internal sealed class SettingPath
{
	private SettingPath(IReadOnlyList<SettingPathSegment> segments)
	{
		Segments = segments;
	}

	public IReadOnlyList<SettingPathSegment> Segments { get; }

	public static SettingPath From(IReadOnlyList<SettingPathSegment> segments)
	{
		if (segments is null || segments.Count == 0)
			throw new ArgumentException("A path needs at least one segment.", nameof(segments));
		return new SettingPath(segments);
	}

	/// <summary>
	/// Reads text such as <c>LlmSettings.Prompts[0].Hotkey</c>. Answers false for anything
	/// that is not that shape: an empty step, a missing bracket, a negative or non-numeric
	/// index, or an index on a step with no name.
	/// </summary>
	public static bool TryParse(string? text, out SettingPath? path)
	{
		path = null;
		if (string.IsNullOrWhiteSpace(text))
			return false;

		var segments = new List<SettingPathSegment>();
		foreach (string rawPart in text.Trim().Split('.'))
		{
			string part = rawPart.Trim();
			if (part.Length == 0)
				return false;

			int open = part.IndexOf('[');
			if (open < 0)
			{
				if (part.IndexOf(']') >= 0 || !IsName(part))
					return false;
				segments.Add(new SettingPathSegment(part, null));
				continue;
			}

			if (open == 0 || part[^1] != ']')
				return false;

			string name = part[..open];
			string indexText = part[(open + 1)..^1];
			if (!IsName(name)
				|| indexText.Length == 0
				|| !int.TryParse(indexText, NumberStyles.None, CultureInfo.InvariantCulture, out int index))
				return false;

			segments.Add(new SettingPathSegment(name, index));
		}

		path = new SettingPath(segments);
		return true;
	}

	public SettingPath Append(string property, int? index = null)
	{
		var segments = new List<SettingPathSegment>(Segments) { new(property, index) };
		return new SettingPath(segments);
	}

	public static SettingPath Root(string property, int? index = null) =>
		new(new[] { new SettingPathSegment(property, index) });

	public override string ToString()
	{
		var builder = new StringBuilder();
		for (int i = 0; i < Segments.Count; i++)
		{
			if (i > 0)
				builder.Append('.');
			builder.Append(Segments[i].Property);
			if (Segments[i].Index is int index)
				builder.Append('[').Append(index.ToString(CultureInfo.InvariantCulture)).Append(']');
		}
		return builder.ToString();
	}

	private static bool IsName(string text)
	{
		if (text.Length == 0 || !(char.IsLetter(text[0]) || text[0] == '_'))
			return false;
		foreach (char c in text)
		{
			if (!char.IsLetterOrDigit(c) && c != '_')
				return false;
		}
		return true;
	}
}
