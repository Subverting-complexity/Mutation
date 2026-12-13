using System;

namespace Mutation.Ui.Core;

/// <summary>
/// The rules behind the invisible system caret that lets magnifiers follow the text cursor
/// (issue #472), kept apart from WinUI and Win32 so they can be tested on their own.
/// </summary>
internal static class CaretGeometry
{
	/// <summary>
	/// Which end of a selection the cursor sits at. WinUI reports a selection only as start
	/// and length, but the cursor is at the end the user is moving: Shift+Left moves the start,
	/// Shift+Right moves the end. Whichever end changed is where the cursor is; when neither
	/// did, it stays where it was. With no selection both ends are the same place.
	/// </summary>
	public static bool CursorAtStart(int previousStart, int previousEnd, int start, int end, bool previousAtStart)
	{
		if (start == end)
			return false;
		bool startMoved = start != previousStart;
		bool endMoved = end != previousEnd;
		if (startMoved && !endMoved)
			return true;
		if (endMoved && !startMoved)
			return false;
		return previousAtStart;
	}

	/// <summary>
	/// Keeps a caret rectangle, in the text box's own coordinates, inside the box. A cursor
	/// scrolled out of view is shown at the nearest edge, so a magnifier never pans off the box.
	/// </summary>
	public static (double X, double Y, double Height) ClampToBox(double x, double y, double height, double boxWidth, double boxHeight)
	{
		double h = Math.Max(1, Math.Min(height, boxHeight));
		double clampedX = Math.Clamp(x, 0, Math.Max(0, boxWidth - 1));
		double clampedY = Math.Clamp(y, 0, Math.Max(0, boxHeight - h));
		return (clampedX, clampedY, h);
	}

	/// <summary>
	/// Converts a point and height in device-independent units to whole physical pixels at
	/// the window's scale. Rounding the top and the bottom, rather than the height, keeps the
	/// caret covering the line it is drawn on.
	/// </summary>
	public static (int X, int Y, int Height) ToPhysicalPixels(double x, double y, double height, double scale)
	{
		int top = (int)Math.Round(y * scale);
		int bottom = (int)Math.Round((y + height) * scale);
		return ((int)Math.Round(x * scale), top, Math.Max(1, bottom - top));
	}
}
