using System;
using System.Collections.Generic;
using Mutation.Ui.Services;
using Windows.System;

namespace Mutation.Ui.Core;

/// <summary>
/// The access keys of the main window's controls: the letter the user presses with Alt to
/// press a button (issue #478).
/// <para>
/// The voice settings command is a main-window-only shortcut, Alt+A by default. Alt with a
/// letter is also how an access key is pressed, so a shortcut that matched one would press the
/// button as well, or instead. The Hotkeys page and the voice settings engine both refuse such
/// a shortcut, and they read this list to know which letters are taken.
/// </para>
/// <para>
/// The list must match the <c>AccessKey</c> values in <c>MainWindow.xaml</c>. A test reads the
/// XAML and fails when the two differ, or when two controls share a letter.
/// </para>
/// </summary>
internal static class MainWindowAccessKeys
{
	/// <summary>One access key and how the control it presses is named in a sentence.</summary>
	internal sealed record Entry(char Letter, string ControlName);

	public static readonly IReadOnlyList<Entry> All = new[]
	{
		new Entry('H', "the main window's Menu button"),
		new Entry('G', "the main window's User guide button"),
		new Entry('M', "the main window's Toggle microphone button"),
		new Entry('R', "the main window's Record button"),
		new Entry('F', "the main window's Format with rules button"),
		new Entry('L', "the main window's Process with LLM button"),
		new Entry('S', "the main window's Screenshot to clipboard button"),
		new Entry('C', "the main window's OCR clipboard button"),
		new Entry('D', "the main window's OCR clipboard left to right button"),
		new Entry('O', "the main window's Screenshot and OCR button"),
		new Entry('B', "the main window's Screenshot and OCR left to right button"),
		new Entry('N', "the main window's OCR documents button"),
		new Entry('T', "the main window's Speak clipboard text button"),
	};

	/// <summary>
	/// The control whose access key <paramref name="hotkeyText"/> would press, or null when it
	/// presses none. Only Alt with a letter and no other modifier is an access key press.
	/// </summary>
	public static string? HolderOf(string? hotkeyText)
	{
		if (!Hotkey.TryParse(hotkeyText, out Hotkey? hotkey))
			return null;
		if (!hotkey.Alt || hotkey.Control || hotkey.Shift || hotkey.Win)
			return null;
		if (hotkey.Key < VirtualKey.A || hotkey.Key > VirtualKey.Z)
			return null;

		char letter = (char)('A' + (hotkey.Key - VirtualKey.A));
		foreach (var entry in All)
		{
			if (entry.Letter == letter)
				return entry.ControlName;
		}

		return null;
	}
}
