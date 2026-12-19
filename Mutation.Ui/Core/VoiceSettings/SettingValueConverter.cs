using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>The outcome of turning a proposed JSON value into the setting's own type.</summary>
internal readonly record struct SettingConversion(bool Succeeded, object? Value, string? Problem)
{
	public static SettingConversion Ok(object? value) => new(true, value, null);

	public static SettingConversion Fail(string problem) => new(false, null, problem);
}

/// <summary>
/// Turns a value the AI model proposed into the type the setting holds (issue #476). It is
/// strict on purpose: 8.5 is not a whole number and is refused rather than cut down to 8,
/// and a number is not an option name. A loose conversion would apply a value the user
/// never asked for, which is worse than saying the request did not fit.
/// </summary>
internal static class SettingValueConverter
{
	public static SettingConversion Convert(SettingDescriptor descriptor, JToken? token, string displayName)
	{
		string shown = Show(token);

		if (token is null || token.Type == JTokenType.Null)
		{
			if (descriptor.CanBeEmpty)
				return SettingConversion.Ok(null);
			return SettingConversion.Fail(VoiceSettingsMessages.CannotBeEmpty(displayName));
		}

		Type type = descriptor.ValueType;

		if (descriptor.Kind == SettingKind.ChoiceList)
			return ConvertChoiceList(descriptor, token, displayName, shown);

		if (type == typeof(string))
		{
			return token.Type == JTokenType.String
				? SettingConversion.Ok(token.Value<string>())
				: SettingConversion.Fail(VoiceSettingsMessages.WrongType(displayName, ExpectedWords(descriptor), shown));
		}

		if (type == typeof(bool))
		{
			if (token.Type == JTokenType.Boolean)
				return SettingConversion.Ok(token.Value<bool>());
			if (token.Type == JTokenType.String && bool.TryParse(token.Value<string>(), out bool parsed))
				return SettingConversion.Ok(parsed);
			return SettingConversion.Fail(VoiceSettingsMessages.WrongType(displayName, ExpectedWords(descriptor), shown));
		}

		if (type.IsEnum)
		{
			if (TryParseEnum(type, token, out object? member))
				return SettingConversion.Ok(member);
			return SettingConversion.Fail(VoiceSettingsMessages.WrongType(displayName, ExpectedWords(descriptor), shown));
		}

		if (SettingDescriptor.IsNumber(type))
		{
			if (TryParseNumber(type, token, out object? number))
				return SettingConversion.Ok(number);
			return SettingConversion.Fail(VoiceSettingsMessages.WrongType(displayName, ExpectedWords(descriptor), shown));
		}

		return SettingConversion.Fail(VoiceSettingsMessages.WrongType(displayName, ExpectedWords(descriptor), shown));
	}

	/// <summary>What a reason says the setting needs, for example "a whole number".</summary>
	public static string ExpectedWords(SettingDescriptor descriptor)
	{
		Type type = descriptor.ValueType;
		return descriptor.Kind switch
		{
			SettingKind.YesNo => "true or false",
			SettingKind.Hotkey => "a shortcut written as text, such as CTRL+SHIFT+Q",
			SettingKind.ChoiceList => "a list of its options",
			SettingKind.Choice => "one of its options",
			SettingKind.Number when type == typeof(int) || type == typeof(long) || type == typeof(short) => "a whole number",
			SettingKind.Number => "a number",
			_ => "text",
		};
	}

	/// <summary>How a proposed value is quoted in a reason.</summary>
	public static string Show(JToken? token)
	{
		if (token is null || token.Type == JTokenType.Null)
			return "an empty value";
		if (token.Type == JTokenType.String)
			return $"\"{token.Value<string>()}\"";
		return token.ToString(Formatting.None);
	}

	private static SettingConversion ConvertChoiceList(SettingDescriptor descriptor, JToken token, string displayName, string shown)
	{
		Type itemType = descriptor.ItemType!;
		if (token is not JArray array)
			return SettingConversion.Fail(VoiceSettingsMessages.WrongType(displayName, ExpectedWords(descriptor), shown));

		var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(itemType))!;
		foreach (var item in array)
		{
			if (!TryParseEnum(itemType, item, out object? member))
			{
				return SettingConversion.Fail(VoiceSettingsMessages.NotAnOption(
					displayName, Show(item), Enum.GetNames(itemType)));
			}
			if (!list.Contains(member))
				list.Add(member);
		}

		return SettingConversion.Ok(list);
	}

	private static bool TryParseEnum(Type type, JToken token, out object? member)
	{
		member = null;
		if (token.Type != JTokenType.String)
			return false;

		string text = (token.Value<string>() ?? string.Empty).Trim();

		// Names only. Enum.TryParse would also take "3", or "1, 2" for a combination,
		// and neither is something the options list ever offered.
		foreach (string name in Enum.GetNames(type))
		{
			if (string.Equals(name, text, StringComparison.OrdinalIgnoreCase))
			{
				member = Enum.Parse(type, name);
				return true;
			}
		}

		return false;
	}

	private static bool TryParseNumber(Type type, JToken token, out object? number)
	{
		number = null;
		decimal value;

		switch (token.Type)
		{
			case JTokenType.Integer:
			case JTokenType.Float:
				try
				{
					value = token.Value<decimal>();
				}
				catch (Exception ex) when (ex is OverflowException or FormatException or InvalidCastException)
				{
					return false;
				}
				break;
			case JTokenType.String:
				if (!decimal.TryParse(token.Value<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
					return false;
				break;
			default:
				return false;
		}

		try
		{
			if (type == typeof(decimal))
			{
				number = value;
				return true;
			}
			if (type == typeof(double))
			{
				number = (double)value;
				return true;
			}
			if (type == typeof(float))
			{
				number = (float)value;
				return true;
			}

			if (value != decimal.Truncate(value))
				return false;

			if (type == typeof(int))
				number = decimal.ToInt32(value);
			else if (type == typeof(long))
				number = decimal.ToInt64(value);
			else if (type == typeof(short))
				number = decimal.ToInt16(value);
			else
				return false;

			return true;
		}
		catch (OverflowException)
		{
			return false;
		}
	}
}
