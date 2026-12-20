using System;
using System.IO;

namespace Mutation.Ui.Services;

/// <summary>
/// Finds the user guide's contents page on disk.
///
/// The guide ships beside the executable, under a UserGuide folder, copied there
/// from Documentation\UserGuide\html by the build. Keeping the lookup separate
/// from the launching means the interesting part - deciding where the guide is
/// and what to say when it is missing - can be tested without opening a browser.
/// </summary>
public static class UserGuideLocator
{
	/// <summary>Folder beside the executable that holds the generated pages.</summary>
	public const string GuideFolderName = "UserGuide";

	/// <summary>The page the button opens.</summary>
	public const string IndexFileName = "index.html";

	/// <summary>The "Changing settings by voice" chapter, which the voice settings menu item opens.</summary>
	public const string VoiceSettingsChapterFileName = "voice-settings.html";

	/// <summary>Where the guide was looked for, and whether it was there.</summary>
	/// <param name="Found">True when the page exists.</param>
	/// <param name="IndexPath">Full path to the page looked for, whether or not it exists.</param>
	/// <param name="ErrorMessage">
	/// A sentence explaining what to do about it, or null when <paramref name="Found"/> is true.
	/// </param>
	public sealed record Result(bool Found, string IndexPath, string? ErrorMessage);

	/// <summary>
	/// Works out the path to the guide's contents page relative to the folder the
	/// application is running from.
	/// </summary>
	public static string GetIndexPath(string baseDirectory)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

		return Path.Combine(baseDirectory, GuideFolderName, IndexFileName);
	}

	/// <summary>
	/// Locates the guide, reporting a message a non-technical user can act on if it
	/// is not there.
	/// </summary>
	public static Result Locate(string baseDirectory) =>
		LocateChapter(baseDirectory, IndexFileName);

	/// <summary>
	/// Locates one page of the guide, such as <see cref="VoiceSettingsChapterFileName"/>, with
	/// the same message as <see cref="Locate"/> when it is not there.
	/// </summary>
	/// <param name="baseDirectory">The folder the application is running from.</param>
	/// <param name="chapterFileName">The page's file name, for example "voice-settings.html".</param>
	public static Result LocateChapter(string baseDirectory, string chapterFileName)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);
		ArgumentException.ThrowIfNullOrWhiteSpace(chapterFileName);

		string pagePath = Path.Combine(baseDirectory, GuideFolderName, chapterFileName);

		if (File.Exists(pagePath))
		{
			return new Result(Found: true, pagePath, ErrorMessage: null);
		}

		return new Result(
			Found: false,
			pagePath,
			$"The user guide could not be found at {pagePath}. It is installed alongside Mutation, " +
			"so reinstalling should restore it.");
	}
}
