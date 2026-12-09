using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Mutation.Ui.Services;
using Windows.System;

namespace Mutation.Ui.Core;

/// <summary>
/// The keys a hold shortcut is made of, as Windows key codes, so that each poll can ask
/// whether any of them is still down.
/// </summary>
/// <remarks>
/// A modifier is polled by its generic code (Alt as <c>VK_MENU</c>), which is down when
/// either the left or the right key is. Win has no generic code, so both Win keys are polled.
/// The recording stops only when every key here is up: someone who lets go of E before Alt
/// is still holding the shortcut, and a stop on the first key up would cut them off.
/// </remarks>
public sealed class HoldChord
{
	internal const string ModifierOnlyReason = "A modifier key on its own cannot be a hold shortcut.";

	private const int VkShift = 0x10;
	private const int VkControl = 0x11;
	private const int VkMenu = 0x12;
	private const int VkLeftWindows = 0x5B;
	private const int VkRightWindows = 0x5C;

	private static readonly HashSet<VirtualKey> ModifierKeys = new()
	{
		VirtualKey.Shift, VirtualKey.Control, VirtualKey.Menu,
		VirtualKey.LeftShift, VirtualKey.RightShift,
		VirtualKey.LeftControl, VirtualKey.RightControl,
		VirtualKey.LeftMenu, VirtualKey.RightMenu,
		VirtualKey.LeftWindows, VirtualKey.RightWindows,
	};

	private HoldChord(IReadOnlyList<int> virtualKeys) => VirtualKeys = virtualKeys;

	/// <summary>The key codes polled for this shortcut, main key first.</summary>
	public IReadOnlyList<int> VirtualKeys { get; }

	/// <summary>
	/// The keys to poll for <paramref name="hotkey"/>. Refuses a shortcut whose main key is
	/// itself a modifier, such as Right Ctrl: holding it while typing a capital letter or
	/// using another shortcut would start a recording, which is out of scope (issue #467).
	/// </summary>
	public static bool TryFrom(Hotkey hotkey, [NotNullWhen(true)] out HoldChord? chord, [NotNullWhen(false)] out string? reason)
	{
		ArgumentNullException.ThrowIfNull(hotkey);

		if (hotkey.Key == VirtualKey.None || ModifierKeys.Contains(hotkey.Key))
		{
			chord = null;
			reason = ModifierOnlyReason;
			return false;
		}

		var keys = new List<int> { (int)hotkey.Key };
		if (hotkey.Control) keys.Add(VkControl);
		if (hotkey.Shift) keys.Add(VkShift);
		if (hotkey.Alt) keys.Add(VkMenu);
		if (hotkey.Win)
		{
			keys.Add(VkLeftWindows);
			keys.Add(VkRightWindows);
		}

		chord = new HoldChord(keys);
		reason = null;
		return true;
	}

	/// <summary>
	/// Held when any key is down. Otherwise Unknown when any key could not be read, and
	/// Released only when every key was read as up.
	/// </summary>
	public KeyHoldReading Read(IKeyStateProbe probe)
	{
		ArgumentNullException.ThrowIfNull(probe);

		bool unknown = false;
		foreach (int key in VirtualKeys)
		{
			switch (probe.IsDown(key))
			{
				case true:
					return KeyHoldReading.Held;
				case null:
					unknown = true;
					break;
			}
		}

		return unknown ? KeyHoldReading.Unknown : KeyHoldReading.Released;
	}
}
