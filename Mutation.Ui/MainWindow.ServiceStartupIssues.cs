using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Mutation.Ui.Services;

namespace Mutation.Ui;

// Telling the user at startup which services could not be built from the saved settings,
// with a way straight to the page that fixes them (issue #480).
public sealed partial class MainWindow
{
	/// <summary>
	/// Names each service that is not in use because of a problem in its saved settings, and
	/// offers to open Settings on the page that fixes the first one. Like every other startup
	/// notice it is an in-app dialog whose title and text a screen reader reads on open, with
	/// a system message box as the fallback when the dialog cannot be shown.
	/// </summary>
	internal async Task ShowServiceStartupIssuesAsync(IReadOnlyList<ServiceStartupIssue> issues)
	{
		if (issues.Count == 0)
			return;

		string title = ServiceStartupNotice.Title(issues);
		string message = ServiceStartupNotice.Message(issues);

		bool openSettings;
		bool shown = false;
		ContentDialogResult result = ContentDialogResult.None;
		if (Content is FrameworkElement rootElement && rootElement.XamlRoot is not null)
		{
			var dialog = new ContentDialog
			{
				Title = title,
				Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
				PrimaryButtonText = ServiceStartupNotice.OpenSettingsButtonText,
				CloseButtonText = ServiceStartupNotice.CloseButtonText,
				DefaultButton = ContentDialogButton.Primary,
				XamlRoot = rootElement.XamlRoot,
				RequestedTheme = rootElement.ActualTheme
			};
			AutomationProperties.SetName(dialog, title);
			AutomationProperties.SetHelpText(dialog, message);

			(result, shown) = await ShowDialogCoreAsync(dialog);
		}

		if (shown)
			openSettings = result == ContentDialogResult.Primary;
		else
			openSettings = AskServiceStartupIssuesMessageBox(title, message + ServiceStartupNotice.MessageBoxQuestion);

		if (!openSettings)
			return;

		// Yield a dispatcher turn so the notice fully closes before the Settings dialog
		// opens (WinUI allows only one ContentDialog at a time).
		await YieldToDispatcherAsync();
		await ShowSettingsDialogAsync(ServiceStartupNotice.SettingsPageKey(issues));
	}

	// Owned by the main window for the same reason as ShowNoticeMessageBox: an unowned box
	// can open hidden behind it.
	private bool AskServiceStartupIssuesMessageBox(string title, string message)
	{
		System.Windows.Forms.DialogResult answer;
		try
		{
			var owner = new Win32WindowHandle(WinRT.Interop.WindowNative.GetWindowHandle(this));
			answer = System.Windows.Forms.MessageBox.Show(
				owner, message, title,
				System.Windows.Forms.MessageBoxButtons.YesNo,
				System.Windows.Forms.MessageBoxIcon.Warning);
		}
		catch (Exception ex)
		{
			Debug.WriteLine($"Owned service startup message box failed: {ex.Message}");
			answer = System.Windows.Forms.MessageBox.Show(
				message, title,
				System.Windows.Forms.MessageBoxButtons.YesNo,
				System.Windows.Forms.MessageBoxIcon.Warning);
		}
		return answer == System.Windows.Forms.DialogResult.Yes;
	}
}
