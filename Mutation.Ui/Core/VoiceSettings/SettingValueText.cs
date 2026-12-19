using System;
using System.Collections;
using System.Globalization;
using System.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// How a setting's value is written in the confirmation window's value boxes (issue #477).
/// <para>
/// Unlike <see cref="SettingValueDisplay"/>, which writes a value inside a sentence and so
/// puts text in quotation marks, this writes the value on its own. A prompt's instructions
/// are shown exactly as saved, line breaks and all, so the user can read the whole text in
/// the box.
/// </para>
/// </summary>
internal static class SettingValueText
{
	public const string Empty = "Empty";

	public const string On = "On";

	public const string Off = "Off";

	public const string NoItems = "None";

	public static string Of(object? value) => value switch
	{
		null => Empty,
		string text when text.Length == 0 => Empty,
		string text => text,
		bool flag => flag ? On : Off,
		IFormattable number when value is not Enum => number.ToString(null, CultureInfo.InvariantCulture),
		IEnumerable items => FormatList(items),
		_ => value.ToString() ?? string.Empty,
	};

	private static string FormatList(IEnumerable items)
	{
		var parts = items.Cast<object?>().Select(item => item?.ToString() ?? string.Empty).ToList();
		return parts.Count == 0 ? NoItems : string.Join(", ", parts);
	}
}
