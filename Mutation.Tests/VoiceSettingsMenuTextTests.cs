using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>
/// The main window's menu item for the voice settings command names the shortcut the user
/// has set (issue #491).
/// </summary>
public class VoiceSettingsMenuTextTests
{
	[Theory]
	[InlineData("ALT+A", "Change settings by voice (hold Alt+A)")]
	[InlineData("CTRL+SHIFT+F9", "Change settings by voice (hold Ctrl+Shift+F9)")]
	[InlineData("alt+a", "Change settings by voice (hold Alt+A)")]
	[InlineData(" WIN + B ", "Change settings by voice (hold Win+B)")]
	[InlineData("", "Change settings by voice (shortcut turned off)")]
	[InlineData("   ", "Change settings by voice (shortcut turned off)")]
	[InlineData(null, "Change settings by voice (shortcut turned off)")]
	[InlineData("+", "Change settings by voice (shortcut turned off)")]
	public void Names_the_shortcut_as_a_menu_would(string? shortcut, string expected)
	{
		Assert.Equal(expected, VoiceSettingsMenuText.For(shortcut));
	}

	[Fact]
	public void The_default_shortcut_gives_the_text_the_issue_asks_for()
	{
		Assert.Equal(
			"Change settings by voice (hold Alt+A)",
			VoiceSettingsMenuText.For(CognitiveSupport.SpeechToTextSettings.DefaultVoiceSettingsCommandHotKey));
	}
}
