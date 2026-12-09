using Mutation.Ui.Core;
using System;
using System.Runtime.InteropServices;

namespace Mutation.Ui.Services;

/// <summary>
/// Asks Windows whether a key is down right now, through <c>GetAsyncKeyState</c>. All
/// P/Invoke and no rules; the hold-to-talk rules live in <see cref="HoldToTalkTracker"/>.
/// </summary>
/// <remarks>
/// <c>GetAsyncKeyState</c> reads the physical key state, whichever app is in front, so it
/// sees the release of a shortcut pressed in another app. Behind a locked screen it reports
/// every key as up, which the tracker takes as a release: the recording stops rather than
/// running on while nobody can be holding the keys.
/// </remarks>
internal sealed class Win32KeyStateProbe : IKeyStateProbe
{
	private const int KeyDownBit = 0x8000;

	[DllImport("user32.dll", SetLastError = false)]
	private static extern short GetAsyncKeyState(int vKey);

	public bool? IsDown(int virtualKey)
	{
		try
		{
			return (GetAsyncKeyState(virtualKey) & KeyDownBit) != 0;
		}
		catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or MarshalDirectiveException)
		{
			// Cannot tell, which the tracker treats as a release.
			return null;
		}
	}
}
