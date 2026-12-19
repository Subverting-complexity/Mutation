using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CognitiveSupport.VoiceSettings;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// What the voice settings command knows about one settings property: its kind, whether it
/// is denied, its range, where its options come from, and whether it holds a shortcut
/// (issue #476). Everything here is read from the property and the marks on it, so the
/// settings model stays the one place that says how each setting behaves.
/// </summary>
internal sealed class SettingDescriptor
{
	private static readonly ConcurrentDictionary<Type, IReadOnlyList<SettingDescriptor>> Cache = new();

	private SettingDescriptor(PropertyInfo property)
	{
		Property = property;
		Type declared = property.PropertyType;
		Type? underlying = Nullable.GetUnderlyingType(declared);
		ValueType = underlying ?? declared;

		Denied = property.GetCustomAttribute<VoiceDeniedAttribute>();
		AddOnly = property.GetCustomAttribute<VoiceAddOnlyAttribute>();
		Range = property.GetCustomAttribute<SettingRangeAttribute>();
		Hotkey = property.GetCustomAttribute<HotkeySettingAttribute>();
		ItemName = property.GetCustomAttribute<VoiceItemNameAttribute>();
		ChoiceSource = property.GetCustomAttribute<VoiceChoicesAttribute>()?.Source;
		IsWritable = property.SetMethod is { IsPublic: true };

		if (underlying is not null)
			CanBeEmpty = true;
		else if (!declared.IsValueType)
			// A new context each time: the type is not safe to share between threads.
			CanBeEmpty = new NullabilityInfoContext().Create(property).WriteState != NullabilityState.NotNull;

		ItemType = ListItemType(ValueType);
		Kind = Classify();
	}

	public PropertyInfo Property { get; }

	public string Name => Property.Name;

	/// <summary>The property's type with any <see cref="Nullable{T}"/> removed.</summary>
	public Type ValueType { get; }

	/// <summary>For a list, the type of one item.</summary>
	public Type? ItemType { get; }

	public SettingKind Kind { get; }

	public VoiceDeniedAttribute? Denied { get; }

	public bool IsDenied => Denied is not null;

	/// <summary>Set when the setting may be filled in on a new list item but not changed on an existing one.</summary>
	public VoiceAddOnlyAttribute? AddOnly { get; }

	public SettingRangeAttribute? Range { get; }

	public HotkeySettingAttribute? Hotkey { get; }

	public VoiceItemNameAttribute? ItemName { get; }

	public VoiceChoiceSource? ChoiceSource { get; }

	public bool IsWritable { get; }

	/// <summary>True when the setting may be cleared: a nullable number, or text that may be null.</summary>
	public bool CanBeEmpty { get; }

	public bool IsArray => ValueType.IsArray;

	/// <summary>True for the kinds that hold one value the voice command sets directly.</summary>
	public bool IsValue => Kind is SettingKind.Text or SettingKind.Number or SettingKind.YesNo
		or SettingKind.Choice or SettingKind.Hotkey or SettingKind.ChoiceList;

	/// <summary>
	/// The public, readable properties of <paramref name="type"/> in declaration order,
	/// skipping indexers. Read once per type and kept.
	/// </summary>
	public static IReadOnlyList<SettingDescriptor> PropertiesOf(Type type) =>
		Cache.GetOrAdd(type, static t => t
			.GetProperties(BindingFlags.Public | BindingFlags.Instance)
			.Where(p => p.GetIndexParameters().Length == 0 && p.GetMethod is { IsPublic: true })
			.OrderBy(p => p.MetadataToken)
			.Select(p => new SettingDescriptor(p))
			.ToList());

	/// <summary>The property called <paramref name="name"/>, ignoring case, or null.</summary>
	public static SettingDescriptor? Find(Type type, string name)
	{
		var properties = PropertiesOf(type);
		return properties.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.Ordinal))
			?? properties.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>The property of an item type marked as the item's name, or null.</summary>
	public static SettingDescriptor? NameOf(Type itemType) =>
		PropertiesOf(itemType).FirstOrDefault(d => d.ItemName is not null);

	private SettingKind Classify()
	{
		if (ValueType == typeof(string))
		{
			if (Hotkey is not null)
				return SettingKind.Hotkey;
			return ChoiceSource is not null ? SettingKind.Choice : SettingKind.Text;
		}

		if (ValueType == typeof(bool))
			return SettingKind.YesNo;

		if (ValueType.IsEnum)
			return SettingKind.Choice;

		if (IsNumber(ValueType))
			return ChoiceSource is not null ? SettingKind.Choice : SettingKind.Number;

		if (ItemType is not null)
		{
			if (ItemType.IsEnum)
				return SettingKind.ChoiceList;
			if (ItemType.IsClass && ItemType != typeof(string))
				return SettingKind.List;
			return SettingKind.Unsupported;
		}

		if (ValueType.IsClass && !typeof(IEnumerable).IsAssignableFrom(ValueType))
			return SettingKind.Section;

		return SettingKind.Unsupported;
	}

	internal static bool IsNumber(Type type) =>
		type == typeof(int) || type == typeof(long) || type == typeof(double)
		|| type == typeof(decimal) || type == typeof(float) || type == typeof(short);

	private static Type? ListItemType(Type type)
	{
		if (type == typeof(string))
			return null;
		if (type.IsArray)
			return type.GetElementType();
		if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
			return type.GetGenericArguments()[0];
		return null;
	}
}
