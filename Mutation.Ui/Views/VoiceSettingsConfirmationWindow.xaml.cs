using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using CognitiveSupport;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Mutation.Ui.Core;
using Mutation.Ui.Core.VoiceSettings;
using Windows.System;
using WinRT.Interop;

namespace Mutation.Ui.Views;

/// <summary>
/// Shows the changes a voice settings command proposes and lets the user accept or reject
/// them (issue #477). Nothing is applied until the user accepts.
/// <para>
/// It opens at three quarters of the width and height of the screen, centred on the main
/// window, as a modal window the main window owns: the main window cannot be used until this
/// one closes, and gets focus back when it does. The user can resize it.
/// </para>
/// <para>
/// Each change is a row with a tick box, ticked by default, a label with its Settings page,
/// where to find the setting in the Settings window, and the current and new values in
/// read-only text boxes, so long prompt text can be read and ZoomText can follow the text
/// cursor in them. Each row is one group for a screen reader, named with the label, the page
/// and both values; the tick box says whether it is ticked (issue #490). A part of the
/// instruction that will not be applied is an information row with the reason and no tick
/// box, under its own heading, "These parts were not changed".
/// </para>
/// <para>
/// Apply changes has focus when the window opens, so Enter applies, and it sums up the window
/// in its description. It applies only the ticked rows; Reject, Escape and the window's close
/// button apply nothing. With nothing to apply, the window shows only the instruction, the
/// information rows under the heading "Nothing in your request can be changed", and Close.
/// Apply changes with every row unticked applies nothing either, and closes the window;
/// <see cref="ShowAsync"/> says which of these happened, so the main window can say it out
/// loud (issue #478). When the settings changed after the voice command was checked, only
/// Close is left, with focus on it, because applying again could never work.
/// </para>
/// <para>
/// Which buttons and headings show, and what the buttons say, comes from
/// <see cref="VoiceConfirmationLayout"/>; this window only copies it onto its controls.
/// </para>
/// </summary>
public sealed partial class VoiceSettingsConfirmationWindow : Window
{
	/// <summary>The share of the screen's width and height the window opens at.</summary>
	public const double ScreenFraction = 0.75;

	private readonly VoiceChangeConfirmation _confirmation;
	private readonly Func<VoiceChangeConfirmation, VoiceSettingsOutcome> _accept;
	private readonly TaskCompletionSource<VoiceConfirmationResult> _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

	// Holds the main window disabled while this window is open. Null when no owner was given.
	private OwnedModal? _modal;

	// True once Apply failed because the settings changed after the voice command was checked.
	private bool _settingsChangedMeanwhile;

	private VoiceConfirmationLayout _layout = null!;

	// Told once, when the window has opened, whether it came to the front (issue #491).
	private Action<bool>? _onOpened;

	[DllImport("user32.dll")]
	private static extern IntPtr GetForegroundWindow();

	/// <param name="confirmation">What to show: the instruction, the changes and the information rows.</param>
	/// <param name="accept">
	/// Applies the ticked rows, for example <see cref="VoiceChangeAcceptance.Accept"/>. On a
	/// failure the window stays open and shows the problem, so the user can change the ticks
	/// or reject.
	/// </param>
	/// <param name="ownerWindow">The main window's handle. The window is modal to it.</param>
	internal VoiceSettingsConfirmationWindow(
		VoiceChangeConfirmation confirmation,
		Func<VoiceChangeConfirmation, VoiceSettingsOutcome> accept,
		IntPtr ownerWindow)
	{
		_confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
		_accept = accept ?? throw new ArgumentNullException(nameof(accept));

		InitializeComponent();
		Title = VoiceConfirmationText.WindowTitle;
		Closed += Window_Closed;

		FillLabels();
		FillRows();
		ApplyLayout();

		IntPtr hWnd = WindowNative.GetWindowHandle(this);
		Place(AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(hWnd)), ownerWindow);

		if (Content is FrameworkElement content)
		{
			// Listened for on the root, so a control that uses the key itself handles it first
			// and marks it handled.
			content.KeyDown += Root_KeyDown;

			// Focus the button Enter should press, so a screen reader starts on it and the
			// user does not land on a window with nothing focused.
			void FocusDefaultButton(object s, RoutedEventArgs e)
			{
				content.Loaded -= FocusDefaultButton;
				DefaultButton.Focus(FocusState.Programmatic);
				// Low priority, so Windows has finished deciding whether the window may come
				// to the front before it is checked.
				DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => ReportOpened(hWnd));
			}
			content.Loaded += FocusDefaultButton;
		}

		// Last, so nothing above can throw and leave the main window disabled with no window
		// to close.
		if (ownerWindow != IntPtr.Zero)
			_modal = OwnedModal.Attach(hWnd, ownerWindow);
	}

	/// <summary>True once the ticked changes were applied.</summary>
	public bool Applied => _result == VoiceConfirmationResult.Applied;

	// How the window is closing. Rejected unless Apply changes says otherwise, so Escape and
	// the close button need no code of their own.
	private VoiceConfirmationResult _result = VoiceConfirmationResult.Rejected;

	/// <summary>
	/// Opens the window and completes when it closes, saying how: applied, rejected, applied
	/// with nothing ticked, closed with nothing to apply, or closed after the settings changed
	/// meanwhile. The caller announces each one,
	/// so no way out is silent (issue #478).
	/// </summary>
	/// <param name="onOpened">
	/// Called once when the window has opened, with true when it came to the front. Windows
	/// can keep a window behind the app the user is in, and then nobody would know it is
	/// waiting, so the caller plays a sound and says so (issue #491).
	/// </param>
	internal static Task<VoiceConfirmationResult> ShowAsync(
		VoiceChangeConfirmation confirmation,
		Func<VoiceChangeConfirmation, VoiceSettingsOutcome> accept,
		IntPtr ownerWindow,
		Action<bool>? onOpened = null)
	{
		var window = new VoiceSettingsConfirmationWindow(confirmation, accept, ownerWindow);
		window._onOpened = onOpened;
		window.Activate();
		return window._closed.Task;
	}

	private void ReportOpened(IntPtr hWnd)
	{
		Action<bool>? onOpened = _onOpened;
		_onOpened = null;
		if (onOpened is null)
			return;

		try
		{
			onOpened(GetForegroundWindow() == hWnd);
		}
		catch (Exception ex)
		{
			// The window is open and works without the sound or the status.
			ErrorLogger.LogError("Voice settings confirmation window opened", ex);
		}
	}

	private Button DefaultButton => _layout.DefaultButton == VoiceConfirmationButton.Apply ? BtnApply : BtnClose;

	private void FillLabels()
	{
		TxtHeading.Text = VoiceConfirmationText.ChangesHeading;

		TxtInstruction.Header = VoiceConfirmationText.InstructionLabel;
		TxtInstruction.Text = _confirmation.Instruction;
		AutomationProperties.SetName(TxtInstruction, VoiceConfirmationText.InstructionLabel);

		BtnApply.Content = VoiceConfirmationText.Apply;
		BtnReject.Content = VoiceConfirmationText.Reject;
		BtnClose.Content = VoiceConfirmationText.Close;
	}

	/// <summary>
	/// Works out the buttons, headings and button descriptions for the window as it is now,
	/// and shows them. Run on open, after each tick change, so the description of Apply
	/// changes counts the ticks that are there, and after the settings changed meanwhile.
	/// </summary>
	private void ApplyLayout()
	{
		_layout = VoiceConfirmationLayout.For(
			_confirmation.HasChangesToApply,
			_confirmation.Ticked().Count,
			_confirmation.Information.Count,
			_settingsChangedMeanwhile);

		TxtHeading.Visibility = Shown(_layout.ChangesHeadingVisible);
		TxtNotChangedHeading.Text = _layout.NotChangedHeading;
		TxtNotChangedHeading.Visibility = Shown(_layout.NotChangedHeadingVisible);

		BtnApply.Visibility = Shown(_layout.ApplyVisible);
		BtnReject.Visibility = Shown(_layout.RejectVisible);
		BtnClose.Visibility = Shown(_layout.CloseVisible);
		AutomationProperties.SetHelpText(BtnApply, _layout.ApplyHelpText);
		AutomationProperties.SetHelpText(BtnClose, _layout.CloseHelpText);
	}

	private static Visibility Shown(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

	private void FillRows()
	{
		foreach (var row in _confirmation.Changes)
			RowsPanel.Children.Add(ChangeRow(row));
		foreach (string reason in _confirmation.Information)
			InfoPanel.Children.Add(InformationRow(reason));
	}

	private UIElement ChangeRow(VoiceChangeRow row)
	{
		var change = row.Change;
		var group = new AutomationGroup();
		// Without the tick state: the tick box says that itself, so the name is never stale.
		AutomationProperties.SetName(group, VoiceConfirmationText.RowName(change));

		var grid = TwoColumnGrid(rows: 3);

		var tick = new CheckBox
		{
			IsChecked = row.IsTicked,
			Content = new TextBlock
			{
				Text = VoiceConfirmationText.RowLabel(change),
				TextWrapping = TextWrapping.Wrap,
				Style = TextStyle("BodyStrongTextBlockStyle"),
			},
		};
		AutomationProperties.SetName(tick, VoiceConfirmationText.TickBoxName(change));
		void OnTickChanged(object sender, RoutedEventArgs e)
		{
			row.IsTicked = tick.IsChecked == true;
			// A problem from the last Apply was about the old ticks. Once the settings changed
			// meanwhile, though, no tick can fix it, so that problem stays.
			if (!_settingsChangedMeanwhile)
				LiveMessage.Show(TxtProblem, null);
			// Recounts the ticks in the description of Apply changes.
			ApplyLayout();
		}
		tick.Checked += OnTickChanged;
		tick.Unchecked += OnTickChanged;
		Place(grid, tick, row: 0, column: 0, columnSpan: 2);

		var location = new TextBlock
		{
			Text = VoiceConfirmationText.LocationLine(change),
			TextWrapping = TextWrapping.Wrap,
			IsTextSelectionEnabled = true,
			Style = TextStyle("CaptionTextBlockStyle"),
		};
		Place(grid, location, row: 1, column: 0, columnSpan: 2);

		Place(grid, ValueBox(VoiceConfirmationText.CurrentValueLabel, VoiceConfirmationText.CurrentBoxName(change), change.CurrentValue), row: 2, column: 0);
		Place(grid, ValueBox(VoiceConfirmationText.NewValueLabel, VoiceConfirmationText.NewBoxName(change), change.NewValue), row: 2, column: 1);

		group.Content = grid;
		return group;
	}

	private static UIElement InformationRow(string reason)
	{
		var group = new AutomationGroup();
		// Only "Not changed": the reason is read once, from the Reason box.
		AutomationProperties.SetName(group, VoiceConfirmationText.InformationName);

		var grid = TwoColumnGrid(rows: 1);
		var label = new TextBlock
		{
			Text = VoiceConfirmationText.NotChangedLabel,
			TextWrapping = TextWrapping.Wrap,
			VerticalAlignment = VerticalAlignment.Center,
			Style = TextStyle("BodyStrongTextBlockStyle"),
		};
		Place(grid, label, row: 0, column: 0);
		Place(grid, ValueBox(VoiceConfirmationText.ReasonLabel, VoiceConfirmationText.ReasonLabel, reason), row: 0, column: 1);

		group.Content = grid;
		return group;
	}

	/// <summary>
	/// A read-only, multi-line box. A text box rather than a text block because a text box
	/// takes focus and has a text cursor, which a screen reader can read line by line and
	/// ZoomText can follow (issue #472).
	/// </summary>
	private static TextBox ValueBox(string header, string name, string text)
	{
		var box = new TextBox
		{
			Header = header,
			Text = text,
			IsReadOnly = true,
			AcceptsReturn = true,
			TextWrapping = TextWrapping.Wrap,
			MaxHeight = 240,
			VerticalAlignment = VerticalAlignment.Top,
		};
		ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
		AutomationProperties.SetName(box, name);
		return box;
	}

	private static Grid TwoColumnGrid(int rows)
	{
		var grid = new Grid { ColumnSpacing = 12, RowSpacing = 4 };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		for (int i = 0; i < rows; i++)
			grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		return grid;
	}

	private static void Place(Grid grid, FrameworkElement element, int row, int column, int columnSpan = 1)
	{
		Grid.SetRow(element, row);
		Grid.SetColumn(element, column);
		Grid.SetColumnSpan(element, columnSpan);
		grid.Children.Add(element);
	}

	private static Style TextStyle(string key) => (Style)Application.Current.Resources[key];

	/// <summary>
	/// Three quarters of the screen the main window is on, centred on the main window and
	/// kept inside the screen.
	/// </summary>
	private static void Place(AppWindow appWindow, IntPtr ownerWindow)
	{
		WindowId placeOn = ownerWindow != IntPtr.Zero ? Win32Interop.GetWindowIdFromWindow(ownerWindow) : appWindow.Id;
		var displayArea = DisplayArea.GetFromWindowId(placeOn, DisplayAreaFallback.Primary);
		if (displayArea is null)
			return;

		var work = displayArea.WorkArea;
		var owner = ownerWindow != IntPtr.Zero ? AppWindow.GetFromWindowId(placeOn) : null;
		var (ownerX, ownerY, ownerWidth, ownerHeight) = owner is null
			? (work.X, work.Y, work.Width, work.Height)
			: (owner.Position.X, owner.Position.Y, owner.Size.Width, owner.Size.Height);

		var (x, y, width, height) = ModalWindowPlacement.CentredOn(
			work.X, work.Y, work.Width, work.Height,
			ownerX, ownerY, ownerWidth, ownerHeight,
			ScreenFraction);
		appWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));
	}

	private void Root_KeyDown(object sender, KeyRoutedEventArgs e)
	{
		if (e.Handled)
			return;

		if (e.Key == VirtualKey.Escape)
		{
			e.Handled = true;
			Close();
			return;
		}

		// Enter presses the default button from anywhere in the window, as in a standard
		// Windows dialog, so a user who unticks a row with Space can apply at once. A button
		// with focus presses itself instead: Enter on Reject must reject.
		if (e.Key == VirtualKey.Enter && e.OriginalSource is not Button)
		{
			e.Handled = true;
			if (_layout.DefaultButton == VoiceConfirmationButton.Apply)
				TryApply();
			else
				CloseWithoutApplying();
		}
	}

	private void BtnApply_Click(object sender, RoutedEventArgs e) => TryApply();

	// The same handler serves Close, which is shown when there is nothing to apply or the
	// settings changed meanwhile.
	private void BtnReject_Click(object sender, RoutedEventArgs e) => CloseWithoutApplying();

	private void CloseWithoutApplying()
	{
		if (!_confirmation.HasChangesToApply)
		{
			CloseWithNothingToApply();
			return;
		}

		// Rejected, or SettingsChangedMeanwhile when that is already set.
		Close();
	}

	private void CloseWithNothingToApply()
	{
		_result = VoiceConfirmationResult.NothingToApply;
		Close();
	}

	private void TryApply()
	{
		if (_confirmation.Ticked().Count == 0)
		{
			// Everything unticked: nothing is applied. The window closes and the main window
			// says "No changes were ticked, so nothing was changed." out loud, so pressing
			// Apply changes is never answered with silence that sounds like success (issue #478).
			_result = VoiceConfirmationResult.NothingTicked;
			Close();
			return;
		}

		VoiceSettingsOutcome outcome;
		try
		{
			outcome = _accept(_confirmation);
		}
		catch (Exception ex)
		{
			ErrorLogger.LogError("Applying voice settings changes", ex);
			outcome = VoiceSettingsOutcome.Failed(ErrorDialogMessage.ForException(ex, ErrorLogger.PrimaryLogPath));
		}

		if (outcome.Succeeded)
		{
			_result = VoiceConfirmationResult.Applied;
			Close();
			return;
		}

		if (outcome.IsStale)
		{
			// Applying again would fail the same way, so only Close is left. Focus moves to it
			// before Apply changes is hidden under it, so focus is never lost, and before the
			// problem is shown, so the problem is the last thing read.
			_settingsChangedMeanwhile = true;
			_result = VoiceConfirmationResult.SettingsChangedMeanwhile;
			BtnClose.Visibility = Visibility.Visible;
			BtnClose.UpdateLayout();
			BtnClose.Focus(FocusState.Programmatic);
			ApplyLayout();
		}

		// Cleared first, so the same problem a second time is still a change and is read out.
		LiveMessage.Show(TxtProblem, null);
		LiveMessage.Show(TxtProblem, ErrorLogger.RedactSecrets(outcome.Problem ?? string.Empty));
	}

	private void Window_Closed(object sender, WindowEventArgs args)
	{
		Closed -= Window_Closed;
		// A window that closed before it was reported open has nothing left to announce.
		_onOpened = null;
		// Before the window goes, so Windows hands focus back to the main window.
		_modal?.Release();
		if (Content is FrameworkElement content)
			content.KeyDown -= Root_KeyDown;
		// Escape or the close button on a window with nothing to apply is not a rejection:
		// there was nothing to reject.
		if (_result == VoiceConfirmationResult.Rejected && !_confirmation.HasChangesToApply)
			_result = VoiceConfirmationResult.NothingToApply;
		_closed.TrySetResult(_result);
	}
}
