using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Mutation.Ui.Core;
using System;
using System.Collections.Generic;
using Windows.Foundation;

namespace Mutation.Ui.Services;

/// <summary>
/// Keeps an invisible system caret on the text cursor of whichever text box has keyboard
/// focus, in every window of the app, so ZoomText and other magnifiers can follow it
/// (issue #472). See <see cref="Win32SystemCaret"/> for why WinUI needs this.
/// <para>
/// One subscription to WinUI's app-wide focus events covers every text box, including the
/// ones inside a NumberBox or AutoSuggestBox and ones built in code, so no page has to opt in.
/// A PasswordBox is left out: it has no way to report where its cursor is.
/// </para>
/// <para>
/// The caret moves when the cursor or the text changes, when the box is resized, and when
/// the box or anything around it scrolls. It is placed relative to the window, so moving the
/// window needs nothing. Each move waits for WinUI to finish laying the text out, because a
/// position read straight from the event would be where the cursor was a moment ago.
/// </para>
/// </summary>
internal sealed class SystemCaretMirror : IDisposable
{
	/// <summary>
	/// How often the caret is checked while a box has focus. No event reports the window
	/// coming back to the front, or the box being moved by layout around it without being
	/// resized; this check catches both. It is cheap, and it only moves the caret when the
	/// place has changed.
	/// </summary>
	private static readonly TimeSpan RecheckInterval = TimeSpan.FromMilliseconds(250);

	private readonly Win32SystemCaret _caret = new();
	private readonly List<ScrollViewer> _scrollers = new();
	private DispatcherQueue? _dispatcher;
	private DispatcherQueueTimer? _recheck;
	private TextBox? _box;
	private ScrollViewer? _textArea;
	private int _lastStart;
	private int _lastEnd;
	private bool _cursorAtStart;
	private bool _updateQueued;
	private bool _started;

	/// <summary>Starts following focus. Call once, on the UI thread, after the first window exists.</summary>
	public void Start()
	{
		if (_started)
			return;
		_started = true;
		_dispatcher = DispatcherQueue.GetForCurrentThread();
		_recheck = _dispatcher.CreateTimer();
		_recheck.Interval = RecheckInterval;
		_recheck.IsRepeating = true;
		_recheck.Tick += (_, _) => QueueUpdate();
		FocusManager.GotFocus += OnGotFocus;
		FocusManager.LostFocus += OnLostFocus;
	}

	public void Dispose()
	{
		if (_started)
		{
			FocusManager.GotFocus -= OnGotFocus;
			FocusManager.LostFocus -= OnLostFocus;
			_started = false;
		}
		Detach();
	}

	private void OnGotFocus(object? sender, FocusManagerGotFocusEventArgs e)
	{
		if (ReferenceEquals(e.NewFocusedElement, _box))
			return;
		Detach();
		if (e.NewFocusedElement is TextBox box)
			Attach(box);
	}

	private void OnLostFocus(object? sender, FocusManagerLostFocusEventArgs e)
	{
		if (ReferenceEquals(e.OldFocusedElement, _box))
			Detach();
	}

	private void Attach(TextBox box)
	{
		_box = box;
		_lastStart = box.SelectionStart;
		_lastEnd = box.SelectionStart + box.SelectionLength;
		_cursorAtStart = false;

		box.SelectionChanged += OnBoxChanged;
		box.TextChanged += OnBoxChanged;
		box.SizeChanged += OnBoxChanged;
		box.Unloaded += OnBoxUnloaded;

		// The box's own scroller (its template part) and every scroller it sits in.
		_textArea = FindDescendantScrollViewer(box);
		if (_textArea is not null)
			Watch(_textArea);
		for (DependencyObject? parent = VisualTreeHelper.GetParent(box); parent is not null; parent = VisualTreeHelper.GetParent(parent))
		{
			if (parent is ScrollViewer outer)
				Watch(outer);
		}

		_recheck?.Start();
		QueueUpdate();
	}

	private void Watch(ScrollViewer scroller)
	{
		scroller.ViewChanged += OnViewChanged;
		_scrollers.Add(scroller);
	}

	private void Detach()
	{
		_recheck?.Stop();
		_textArea = null;
		if (_box is not null)
		{
			_box.SelectionChanged -= OnBoxChanged;
			_box.TextChanged -= OnBoxChanged;
			_box.SizeChanged -= OnBoxChanged;
			_box.Unloaded -= OnBoxUnloaded;
			_box = null;
		}
		foreach (ScrollViewer scroller in _scrollers)
			scroller.ViewChanged -= OnViewChanged;
		_scrollers.Clear();
		_caret.Remove();
	}

	private void OnBoxChanged(object sender, object e) => QueueUpdate();

	private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) => QueueUpdate();

	private void OnBoxUnloaded(object sender, RoutedEventArgs e) => Detach();

	private void QueueUpdate()
	{
		// Several events arrive for one key press; one update after layout covers them all.
		if (_updateQueued || _dispatcher is null)
			return;
		_updateQueued = true;
		if (!_dispatcher.TryEnqueue(DispatcherQueuePriority.Low, RunUpdate))
			_updateQueued = false;
	}

	private void RunUpdate()
	{
		_updateQueued = false;
		try
		{
			Update();
		}
		catch (Exception ex)
		{
			// A magnifier aid must never take the app down; the next cursor move tries again.
			System.Diagnostics.Debug.WriteLine($"SystemCaretMirror: update failed: {ex}");
		}
	}

	private void Update()
	{
		TextBox? box = _box;
		XamlRoot? root = box?.XamlRoot;
		if (box is null || root is null || box.ActualWidth <= 0 || box.ActualHeight <= 0)
			return;

		int start = box.SelectionStart;
		int end = start + box.SelectionLength;
		_cursorAtStart = CaretGeometry.CursorAtStart(_lastStart, _lastEnd, start, end, _cursorAtStart);
		_lastStart = start;
		_lastEnd = end;

		Rect local = CursorRect(box, _textArea, _cursorAtStart ? start : end);
		var (x, y, height) = CaretGeometry.ClampToBox(local.X, local.Y, local.Height, box.ActualWidth, box.ActualHeight);
		Point inWindow = box.TransformToVisual(null).TransformPoint(new Point(x, y));
		var (px, py, pheight) = CaretGeometry.ToPhysicalPixels(inWindow.X, inWindow.Y, height, root.RasterizationScale);

		IntPtr window = Win32Interop.GetWindowFromWindowId(root.ContentIslandEnvironment.AppWindowId);
		if (window == IntPtr.Zero)
			return;
		_caret.MoveTo(window, px, py, pheight);
	}

	/// <summary>
	/// Where the cursor is drawn before character <paramref name="index"/>, in the box's own
	/// coordinates. At the very end there is no character to stand before, so it is the
	/// trailing edge of the last one, or the start of a new line when the text ends in one.
	/// An empty box has no characters to measure, so the cursor is put at the start of the
	/// text area, <paramref name="textArea"/>, which sits below any header the box has.
	/// </summary>
	private static Rect CursorRect(TextBox box, ScrollViewer? textArea, int index)
	{
		string text = box.Text ?? string.Empty;
		double lineHeight = box.FontSize * 1.33;
		Point origin = TextOrigin(box, textArea);

		if (text.Length == 0)
			return new Rect(origin.X, origin.Y, 0, lineHeight);

		if (index < text.Length)
			return box.GetRectFromCharacterIndex(index, false);

		char last = text[^1];
		if (last is '\r' or '\n')
		{
			Rect previous = box.GetRectFromCharacterIndex(text.Length - 1, false);
			return new Rect(origin.X, previous.Y + previous.Height, 0, previous.Height);
		}

		return box.GetRectFromCharacterIndex(text.Length - 1, true);
	}

	private static Point TextOrigin(TextBox box, ScrollViewer? textArea)
	{
		if (textArea is not null)
		{
			Point corner = textArea.TransformToVisual(box).TransformPoint(new Point(0, 0));
			Thickness inner = textArea.Padding;
			return new Point(corner.X + inner.Left, corner.Y + inner.Top);
		}
		Thickness pad = box.Padding;
		Thickness border = box.BorderThickness;
		return new Point(border.Left + pad.Left, border.Top + pad.Top);
	}

	private static ScrollViewer? FindDescendantScrollViewer(DependencyObject root)
	{
		int count = VisualTreeHelper.GetChildrenCount(root);
		for (int i = 0; i < count; i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);
			if (child is ScrollViewer scroller)
				return scroller;
			if (FindDescendantScrollViewer(child) is ScrollViewer found)
				return found;
		}
		return null;
	}
}
