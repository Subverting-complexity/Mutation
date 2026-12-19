using System;
using System.Collections.Generic;
using System.Linq;

namespace Mutation.Ui.Core;

/// <summary>
/// Decides whether a saved microphone choice should move the main window's microphone
/// selection, after a settings save (issue #475).
/// <para>
/// The microphone is saved by the name the user saw. When a save names a different
/// microphone from the one in use, and that microphone is plugged in, the window switches to
/// it. When it is not plugged in, nothing changes: dropping the working microphone for one
/// that is not there would leave the user dictating into nothing.
/// </para>
/// </summary>
public static class MicrophoneSettingsSyncPlanner
{
	/// <param name="devices">The microphones now listed.</param>
	/// <param name="savedFriendlyName">The saved microphone name.</param>
	/// <param name="selectedId">The endpoint ID of the microphone in use, or <c>null</c>.</param>
	/// <returns>The microphone to select, or <c>null</c> to leave the selection alone.</returns>
	public static CaptureDeviceInfo? Plan(
		IReadOnlyList<CaptureDeviceInfo> devices,
		string? savedFriendlyName,
		string? selectedId)
	{
		ArgumentNullException.ThrowIfNull(devices);

		if (string.IsNullOrWhiteSpace(savedFriendlyName))
			return null;

		// Already on a microphone with that name. Checked first so two devices sharing one
		// name never make the window hop from one to the other.
		var selected = selectedId is null
			? null
			: devices.FirstOrDefault(d => string.Equals(d.Id, selectedId, StringComparison.OrdinalIgnoreCase));
		if (selected is not null && selected.FriendlyName == savedFriendlyName)
			return null;

		// Null when it is not plugged in: the selection stays where it is.
		return devices.FirstOrDefault(d => d.FriendlyName == savedFriendlyName);
	}
}
