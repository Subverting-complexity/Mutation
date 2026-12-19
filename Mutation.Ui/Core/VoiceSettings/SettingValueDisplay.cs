using System;
using System.Collections;
using System.Globalization;
using System.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>How a setting's value is written for the user to read or hear, for example in "from 8 to 5" (issue #476).</summary>
internal static class SettingValueDisplay
{
	public static string Of(object? value) => value switch
	{
		null => "empty",
		string text when text.Length == 0 => "empty",
		string text => $"\"{text}\"",
		bool flag => flag ? "on" : "off",
		IFormattable number when value is not Enum => number.ToString(null, CultureInfo.InvariantCulture),
		IEnumerable items => FormatList(items),
		_ => value.ToString() ?? string.Empty,
	};

	private static string FormatList(IEnumerable items)
	{
		var parts = items.Cast<object?>().Select(item => item?.ToString() ?? string.Empty).ToList();
		return parts.Count == 0 ? "none" : string.Join(", ", parts);
	}
}
