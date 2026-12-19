using System.Text.RegularExpressions;
using Mutation.Ui.Core;

namespace Mutation.Tests;

/// <summary>
/// The main window's access keys (issue #478). The voice settings command is pressed in the
/// main window as Alt and a letter, which is also how an access key is pressed, so the list in
/// <see cref="MainWindowAccessKeys"/> must match the XAML, and no two controls may share a key.
/// </summary>
public class MainWindowAccessKeysTests
{
	[Fact]
	public void No_two_controls_in_the_main_window_share_an_access_key()
	{
		var letters = AccessKeysInXaml();

		var shared = letters.GroupBy(l => l).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
		Assert.True(shared.Count == 0, "These access keys are used more than once in MainWindow.xaml: " + string.Join(", ", shared));
	}

	[Fact]
	public void The_list_matches_the_access_keys_in_the_XAML()
	{
		Assert.Equal(
			AccessKeysInXaml().OrderBy(l => l).ToArray(),
			MainWindowAccessKeys.All.Select(e => e.Letter).OrderBy(l => l).ToArray());
	}

	[Fact]
	public void OCR_documents_no_longer_shares_Alt_R_with_the_Record_button()
	{
		Assert.Equal("the main window's Record button", MainWindowAccessKeys.HolderOf("ALT+R"));
		Assert.Equal("the main window's OCR documents button", MainWindowAccessKeys.HolderOf("ALT+N"));
	}

	[Fact]
	public void The_default_voice_settings_shortcut_is_no_access_key()
	{
		Assert.Null(MainWindowAccessKeys.HolderOf(CognitiveSupport.SpeechToTextSettings.DefaultVoiceSettingsCommandHotKey));
	}

	[Theory]
	[InlineData("CTRL+ALT+R")]
	[InlineData("SHIFT+ALT+R")]
	[InlineData("R")]
	[InlineData("ALT+F5")]
	[InlineData("")]
	[InlineData(null)]
	[InlineData("not a shortcut")]
	public void Only_Alt_and_a_letter_on_its_own_is_an_access_key_press(string? text)
	{
		Assert.Null(MainWindowAccessKeys.HolderOf(text));
	}

	[Fact]
	public void The_global_default_shortcuts_avoid_every_access_key()
	{
		// A global shortcut on Alt and a letter is taken by Windows before the main window
		// sees it, so that button's access key would never work.
		foreach (var spec in CoreHotkeys.All.Where(s => s.Default is not null))
			Assert.Null(MainWindowAccessKeys.HolderOf(spec.Default));
	}

	private static List<char> AccessKeysInXaml()
	{
		string xaml = File.ReadAllText(Path.Combine(RepositoryRoot(), "Mutation.Ui", "MainWindow.xaml"));
		return Regex.Matches(xaml, "AccessKey=\"(.)\"")
			.Select(m => char.ToUpperInvariant(m.Groups[1].Value[0]))
			.ToList();
	}

	// The solution file marks the repository root, as in ReadmeSettingsCoverageTests.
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
}
