using System;
using System.IO;
using Mutation.Ui.Services;

namespace Mutation.Tests;

/// <summary>
/// Covers finding the user guide that the User guide button on the main window
/// opens. The guide ships beside the executable, so the lookup has to agree with
/// where the build puts it.
/// </summary>
public class UserGuideLocatorTests
{
	[Fact]
	public void GetIndexPath_points_at_the_guide_folder_beside_the_executable()
	{
		string path = UserGuideLocator.GetIndexPath(@"C:\Program Files\Mutation");

		Assert.Equal(@"C:\Program Files\Mutation\UserGuide\index.html", path);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void GetIndexPath_rejects_a_missing_base_directory(string baseDirectory)
	{
		Assert.Throws<ArgumentException>(() => UserGuideLocator.GetIndexPath(baseDirectory));
	}

	[Fact]
	public void GetIndexPath_rejects_a_null_base_directory()
	{
		Assert.Throws<ArgumentNullException>(() => UserGuideLocator.GetIndexPath(null!));
	}

	[Fact]
	public void Locate_finds_the_guide_when_it_is_installed()
	{
		using TempDirectory root = new();
		string guideFolder = Path.Combine(root.Path, UserGuideLocator.GuideFolderName);
		Directory.CreateDirectory(guideFolder);
		string indexPath = Path.Combine(guideFolder, UserGuideLocator.IndexFileName);
		File.WriteAllText(indexPath, "<p>guide</p>");

		UserGuideLocator.Result result = UserGuideLocator.Locate(root.Path);

		Assert.True(result.Found);
		Assert.Equal(indexPath, result.IndexPath);
		Assert.Null(result.ErrorMessage);
	}

	[Fact]
	public void Locate_explains_itself_when_the_guide_is_not_installed()
	{
		using TempDirectory root = new();

		UserGuideLocator.Result result = UserGuideLocator.Locate(root.Path);

		Assert.False(result.Found);
		Assert.NotNull(result.ErrorMessage);
		// The message is read aloud and shown on screen, so it has to say where it
		// looked and what to do - not just that something went wrong.
		Assert.Contains(result.IndexPath, result.ErrorMessage!, StringComparison.Ordinal);
		Assert.Contains("reinstalling", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public void Locate_still_reports_the_path_it_looked_in_when_the_guide_is_missing()
	{
		using TempDirectory root = new();

		UserGuideLocator.Result result = UserGuideLocator.Locate(root.Path);

		Assert.Equal(UserGuideLocator.GetIndexPath(root.Path), result.IndexPath);
	}

	[Fact]
	public void LocateChapter_finds_the_voice_settings_chapter_beside_the_contents_page()
	{
		using TempDirectory root = new();
		string guideFolder = Path.Combine(root.Path, UserGuideLocator.GuideFolderName);
		Directory.CreateDirectory(guideFolder);
		string chapterPath = Path.Combine(guideFolder, UserGuideLocator.VoiceSettingsChapterFileName);
		File.WriteAllText(chapterPath, "<p>voice settings</p>");

		UserGuideLocator.Result result = UserGuideLocator.LocateChapter(root.Path, UserGuideLocator.VoiceSettingsChapterFileName);

		Assert.True(result.Found);
		Assert.Equal(chapterPath, result.IndexPath);
		Assert.Null(result.ErrorMessage);
	}

	[Fact]
	public void LocateChapter_explains_itself_like_Locate_when_the_chapter_is_missing()
	{
		using TempDirectory root = new();

		UserGuideLocator.Result result = UserGuideLocator.LocateChapter(root.Path, UserGuideLocator.VoiceSettingsChapterFileName);

		Assert.False(result.Found);
		Assert.Equal(
			Path.Combine(root.Path, UserGuideLocator.GuideFolderName, UserGuideLocator.VoiceSettingsChapterFileName),
			result.IndexPath);
		Assert.Contains(result.IndexPath, result.ErrorMessage!, StringComparison.Ordinal);
		Assert.Contains("reinstalling", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public void The_voice_settings_chapter_ships_with_the_guide()
	{
		// The menu item opens this page, so a rename in the guide must fail here, not on the
		// user's machine.
		string html = Path.Combine(RepositoryRoot(), "Documentation", "UserGuide", "html", UserGuideLocator.VoiceSettingsChapterFileName);

		Assert.True(File.Exists(html), $"Expected the generated chapter at {html}.");
	}

	// The solution file marks the repository root, as in MainWindowAccessKeysTests.
	private static string RepositoryRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null)
		{
			if (File.Exists(Path.Combine(directory.FullName, "Mutation.slnx")))
				return directory.FullName;
			directory = directory.Parent;
		}

		throw new InvalidOperationException($"Could not find the repository root above {AppContext.BaseDirectory}.");
	}

	private sealed class TempDirectory : IDisposable
	{
		public string Path { get; }

		public TempDirectory()
		{
			Path = System.IO.Path.Combine(
				System.IO.Path.GetTempPath(),
				"mutation-guide-locator-" + Guid.NewGuid().ToString("n"));
			Directory.CreateDirectory(Path);
		}

		public void Dispose()
		{
			try
			{
				Directory.Delete(Path, recursive: true);
			}
			catch (IOException)
			{
				// A locked temp file must not fail the test run.
			}
		}
	}
}
