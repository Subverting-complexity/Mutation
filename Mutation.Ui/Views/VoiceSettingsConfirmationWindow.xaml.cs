using System;
using System.Threading.Tasks;
using CognitiveSupport;
using Microsoft.UI;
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
/// Each change is a row with a tick box, ticked by default, a label, the setting path, and
/// the current and new values in read-only text boxes, so long prompt text can be read and
/// ZoomText can follow the text cursor in them. Each row is one group for a screen reader,
/// named with the label, both values and whether it is ticked. A part of the instruction
/// that will not be applied is an information row with the reason and no tick box.
/// </para>
/// <para>
/// Accept has focus when the window opens, so Enter accepts. Accept applies only the ticked
/// rows; Reject, Escape and the window's close button apply nothing. With nothing to apply,
/// the window shows only the instruction, the information rows and Close. Accept with every
/// row unticked applies nothing either, and closes the window; <see cref="ShowAsync"/> says
/// which of these happened, so the main window can say it out loud (issue #478).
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

	// How the window is closing. Rejected unless Accept says otherwise, so Escape and the
	// close button need no code of their own.
	private VoiceConfirmationResult _result = VoiceConfirmationResult.Rejected;

	/// <summary>
	/// Opens the window and completes when it closes, saying how: applied, rejected, accepted
	/// with nothing ticked, or closed with nothing to apply. The caller announces each one,
	/// so no way out is silent (issue #478).
	/// </summary>
	internal static Task<VoiceConfirmationResult> ShowAsync(
		VoiceChangeConfirmation confirmation,
		Func<VoiceChangeConfirmation, VoiceSettingsOutcome> accept,
		IntPtr ownerWindow)
	{
		var window = new VoiceSettingsConfirmationWindow(confirmation, accept, ownerWindow);
		window.Activate();
		return window._closed.Task;
	}

	private Button DefaultButton => _confirmation.HasChangesToApply ? BtnAccept : BtnClose;

	private void FillLabels()
	{
		bool canApply = _confirmation.HasChangesToApply;

		TxtHeading.Text = VoiceConfirmationText.Heading;
		TxtHeading.Visibility = canApply ? Visibility.Visible : Visibility.Collapsed;

		TxtInstruction.Header = VoiceConfirmationText.InstructionLabel;
		TxtInstruction.Text = _confirmation.Instruction;
		AutomationProperties.SetName(TxtInstruction, VoiceConfirmationText.InstructionLabel);

		BtnAccept.Content = VoiceConfirmationText.Accept;
		BtnReject.Content = VoiceConfirmationText.Reject;
		BtnClose.Content = VoiceConfirmationText.Close;
		BtnAccept.Visibility = canApply ? Visibility.Visible : Visibility.Collapsed;
		BtnReject.Visibility = canApply ? Visibility.Visible : Visibility.Collapsed;
		BtnClose.Visibility = canApply ? Visibility.Collapsed : Visibility.Visible;
	}

	private void FillRows()
	{
		foreach (var row in _confirmation.Changes)
			RowsPanel.Children.Add(ChangeRow(row));
		foreach (string reason in _confirmation.Information)
			RowsPanel.Children.Add(InformationRow(reason));
	}

	private static UIElement ChangeRow(VoiceChangeRow row)
	{
		var change = row.Change;
		var group = new AutomationGroup();
		AutomationProperties.SetName(group, VoiceConfirmationText.RowName(change, row.IsTicked));

		var grid = TwoColumnGrid(rows: 3);

		var tick = new CheckBox
		{
			IsChecked = row.IsTicked,
			Content = new TextBlock
			{
				Text = change.Label,
				TextWrapping = TextWrapping.Wrap,
				Style = TextStyle("BodyStrongTextBlockStyle"),
			},
		};
		AutomationProperties.SetName(tick, VoiceConfirmationText.TickBoxName(change));
		void OnTickChanged(object sender, RoutedEventArgs e)
		{
			row.IsTicked = tick.IsChecked == true;
			// The tick box announces its own new state; the group's name is kept true for
			// the next time focus enters the row.
			AutomationProperties.SetName(group, VoiceConfirmationText.RowName(change, row.IsTicked));
		}
		tick.Checked += OnTickChanged;
		tick.Unchecked += OnTickChanged;
		Place(grid, tick, row: 0, column: 0, columnSpan: 2);

		var path = new TextBlock
		{
			Text = change.Path,
			TextWrapping = TextWrapping.Wrap,
			IsTextSelectionEnabled = true,
			Style = TextStyle("CaptionTextBlockStyle"),
		};
		Place(grid, path, row: 1, column: 0, columnSpan: 2);

		Place(grid, ValueBox(VoiceConfirmationText.CurrentValueLabel, VoiceConfirmationText.CurrentBoxName(change), change.CurrentValue), row: 2, column: 0);
		Place(grid, ValueBox(VoiceConfirmationText.NewValueLabel, VoiceConfirmationText.NewBoxName(change), change.NewValue), row: 2, column: 1);

		group.Content = grid;
		return group;
	}

	private static UIElement InformationRow(string reason)
	{
		var group = new AutomationGroup();
		AutomationProperties.SetName(group, VoiceConfirmationText.InformationName(reason));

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
		// Windows dialog, so a user who unticks a row with Space can accept at once. A button
		// with focus presses itself instead: Enter on Reject must reject.
		if (e.Key == VirtualKey.Enter && e.OriginalSource is not Button)
		{
			e.Handled = true;
			if (_confirmation.HasChangesToApply)
				TryAccept();
			else
				CloseWithNothingToApply();
		}
	}

	private void BtnAccept_Click(object sender, RoutedEventArgs e) => TryAccept();

	private void BtnReject_Click(object sender, RoutedEventArgs e)
	{
		if (!_confirmation.HasChangesToApply)
		{
			// The same handler serves Close, which is shown only when there is nothing to apply.
			CloseWithNothingToApply();
			return;
		}

		Close();
	}

	private void CloseWithNothingToApply()
	{
		_result = VoiceConfirmationResult.NothingToApply;
		Close();
	}

	private void TryAccept()
	{
		if (_confirmation.Ticked().Count == 0)
		{
			// Everything unticked: nothing is applied. The window closes and the main window
			// says "No changes were ticked, so nothing was changed." out loud, so pressing
			// Accept is never answered with silence that sounds like success (issue #478).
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

		// Cleared first, so the same problem a second time is still a change and is read out.
		LiveMessage.Show(TxtProblem, null);
		LiveMessage.Show(TxtProblem, ErrorLogger.RedactSecrets(outcome.Problem ?? string.Empty));
	}

	private void Window_Closed(object sender, WindowEventArgs args)
	{
		Closed -= Window_Closed;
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
