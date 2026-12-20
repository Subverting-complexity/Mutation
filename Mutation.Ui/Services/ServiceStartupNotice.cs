using System;
using System.Collections.Generic;
using System.Linq;

namespace Mutation.Ui.Services;

/// <summary>
/// The words of the startup notice that names each service Mutation could not use because of
/// a problem in its saved settings (issue #480). Kept apart from the dialog so the text can
/// be tested without a window.
/// </summary>
public static class ServiceStartupNotice
{
	public const string OpenSettingsButtonText = "Open Settings";
	public const string CloseButtonText = "Not now";

	public static string Title(IReadOnlyList<ServiceStartupIssue> issues)
	{
		ArgumentNullException.ThrowIfNull(issues);
		return issues.Count == 1 ? "A Service Could Not Start" : "Some Services Could Not Start";
	}

	public static string Message(IReadOnlyList<ServiceStartupIssue> issues)
	{
		ArgumentNullException.ThrowIfNull(issues);
		if (issues.Count == 0)
			throw new ArgumentException("There is nothing to report.", nameof(issues));

		string list = string.Join("\n", issues.Select(issue => $"• {issue.Description}"));
		return
			"Mutation started, but it could not use the following because of a problem in your saved settings:\n\n" +
			list +
			"\n\nEverything else works as usual. Choose Open Settings to fix it. " +
			"The change applies as soon as you save, with no restart.";
	}

	/// <summary>The Settings page to open: the one for the first service listed.</summary>
	public static string SettingsPageKey(IReadOnlyList<ServiceStartupIssue> issues)
	{
		ArgumentNullException.ThrowIfNull(issues);
		if (issues.Count == 0)
			throw new ArgumentException("There is nothing to report.", nameof(issues));
		return issues[0].SettingsPageKey;
	}

	/// <summary>The question added to the message when it has to be shown as a system message box.</summary>
	public static string MessageBoxQuestion => "\n\nDo you want to open Settings now?";
}
