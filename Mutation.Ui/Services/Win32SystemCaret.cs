using System;
using System.Runtime.InteropServices;

namespace Mutation.Ui.Services;

/// <summary>
/// An invisible Win32 system caret, for magnifiers to follow (issue #472).
/// <para>
/// <b>Why.</b> WinUI 3 draws its own text cursor and never creates a system caret, and the
/// system caret is what ZoomText follows: it reads the caret's place from Windows and hears
/// about each move from the caret events Windows raises. With no caret, ZoomText had nothing
/// to follow in any of the app's text boxes. Microsoft's own guidance for programs that draw
/// their own cursor is to keep a system caret in step with it, made from a blank bitmap.
/// </para>
/// <para>
/// <b>Why a blank bitmap, and shown.</b> A caret that is never shown may be ignored as not
/// there. Windows draws a bitmap caret by inverting the screen through the bitmap, so an
/// all-zero bitmap inverts nothing: the caret is shown, and blinks, but cannot be seen. The
/// visible cursor stays WinUI's own.
/// </para>
/// <para>
/// A thread has one caret, owned by one window. Everything here runs on the UI thread, and
/// the caret is made on whichever of the thread's windows has keyboard focus, since WinUI
/// gives focus to a child window inside the top-level one.
/// </para>
/// </summary>
internal sealed class Win32SystemCaret : IDisposable
{
	[StructLayout(LayoutKind.Sequential)]
	private struct POINT
	{
		public int X;
		public int Y;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct RECT
	{
		public int Left, Top, Right, Bottom;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct GUITHREADINFO
	{
		public int cbSize;
		public int flags;
		public IntPtr hwndActive;
		public IntPtr hwndFocus;
		public IntPtr hwndCapture;
		public IntPtr hwndMenuOwner;
		public IntPtr hwndMoveSize;
		public IntPtr hwndCaret;
		public RECT rcCaret;
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool CreateCaret(IntPtr hWnd, IntPtr hBitmap, int nWidth, int nHeight);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool ShowCaret(IntPtr hWnd);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool SetCaretPos(int x, int y);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool DestroyCaret();

	[DllImport("user32.dll")]
	private static extern IntPtr GetFocus();

	[DllImport("user32.dll")]
	private static extern IntPtr GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr processId);

	[DllImport("user32.dll")]
	private static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);

	[DllImport("user32.dll")]
	private static extern bool ScreenToClient(IntPtr hWnd, ref POINT point);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool GetGUIThreadInfo(uint threadId, ref GUITHREADINFO info);

	[DllImport("kernel32.dll")]
	private static extern uint GetCurrentThreadId();

	[DllImport("gdi32.dll")]
	private static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitsPerPixel, byte[] bits);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(IntPtr handle);

	private IntPtr _owner;
	private IntPtr _bitmap;
	private int _height;
	private POINT _position;

	/// <summary>
	/// Puts the caret at (<paramref name="x"/>, <paramref name="y"/>), in physical pixels
	/// from the top-left of <paramref name="topLevelWindow"/>'s client area, and
	/// <paramref name="height"/> pixels tall. Makes the caret first if it is missing, belongs
	/// to another window, or is the wrong height.
	/// <para>
	/// Only while one of this thread's windows is in front. Mutation's text boxes can change
	/// while the user works in another app — a transcript arriving, say — and a caret moving
	/// in a background window could pull the magnifier away from the app the user is in. So
	/// when the app is not in front, the caret is removed instead.
	/// </para>
	/// <para>
	/// Called again and again with the same place while a box has focus, so it only moves
	/// the caret when the place has changed: every move raises an event a magnifier acts on.
	/// </para>
	/// </summary>
	public void MoveTo(IntPtr topLevelWindow, int x, int y, int height)
	{
		IntPtr focus = GetFocus();
		IntPtr foreground = GetForegroundWindow();
		if (focus == IntPtr.Zero || foreground == IntPtr.Zero
			|| GetWindowThreadProcessId(foreground, IntPtr.Zero) != GetCurrentThreadId())
		{
			Remove();
			return;
		}

		var point = new POINT { X = x, Y = y };
		ClientToScreen(topLevelWindow, ref point);
		ScreenToClient(focus, ref point);

		// Something else on the thread may have made or destroyed a caret since: Windows keeps
		// one per thread, so check it is still ours rather than trust what was done last.
		bool made = false;
		if (focus != _owner || height != _height || !StillOurs())
		{
			Create(focus, height);
			made = true;
		}
		if (_owner == IntPtr.Zero)
			return;

		if (made || point.X != _position.X || point.Y != _position.Y)
		{
			SetCaretPos(point.X, point.Y);
			_position = point;
		}
	}

	/// <summary>Removes the caret, if this object made the current one.</summary>
	public void Remove()
	{
		if (_owner != IntPtr.Zero && StillOurs())
			DestroyCaret();
		ReleaseBitmap();
		_owner = IntPtr.Zero;
		_height = 0;
	}

	public void Dispose() => Remove();

	private void Create(IntPtr owner, int height)
	{
		// One pixel wide; a monochrome row is padded to 16 bits, so two zero bytes a row.
		IntPtr bitmap = CreateBitmap(1, height, 1, 1, new byte[2 * height]);
		bool created = bitmap != IntPtr.Zero && CreateCaret(owner, bitmap, 0, 0);
		// CreateCaret replaces any caret the thread had, so the old bitmap is free from here.
		ReleaseBitmap();
		if (!created)
		{
			if (bitmap != IntPtr.Zero)
				DeleteObject(bitmap);
			_owner = IntPtr.Zero;
			_height = 0;
			return;
		}
		_bitmap = bitmap;
		ShowCaret(owner);
		_owner = owner;
		_height = height;
	}

	private bool StillOurs()
	{
		var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
		return GetGUIThreadInfo(GetCurrentThreadId(), ref info) && info.hwndCaret == _owner;
	}

	private void ReleaseBitmap()
	{
		// Windows does not free a caret's bitmap; it is safe to free once the caret is gone
		// or replaced, which is the only time this runs.
		if (_bitmap != IntPtr.Zero)
		{
			DeleteObject(_bitmap);
			_bitmap = IntPtr.Zero;
		}
	}
}
