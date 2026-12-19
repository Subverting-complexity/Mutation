using System.Linq;
using Mutation.Ui.Services;
using Mutation.Ui.Core;

namespace Mutation.Tests;

/// <summary>
/// Covers the row table behind the Hotkeys settings page — which rows Mutation claims from
/// Windows, and which of them therefore accept SendKeys syntax.
/// <para>
/// The two "Send key after…" values are editable from two places, and only one of them used
/// to allow SendKeys syntax. So a <c>^{F5}</c> accepted on the OCR page showed a red
/// "Unsupported key" message on the Hotkeys page, read out as an error, on a setting that was
/// perfectly valid and working — on the page whose whole job is telling the user which
/// shortcuts are wrong (issue #322).
/// </para>
/// <para>
/// The page itself needs a WinUI host and cannot be built here (issue #304), so what is
/// pinned is the table the page reads and the validator it hands the flag to. The remaining
/// gap is one property assignment in <c>BuildRows</c>.
/// </para>
/// </summary>
public class CoreHotkeysTests
{
	private const string SendKeyAfterOcr = "Send key after OCR (optional)";
	private const string SendKeyAfterTranscription = "Send key after transcription (optional)";
	private const string SendKeysValue = "^{F5}";

	private static HotkeySpec SpecFor(string label) =>
		CoreHotkeys.All.Single(s => s.Label == label);

	[Theory]
	[InlineData(SendKeyAfterOcr)]
	[InlineData(SendKeyAfterTranscription)]
	public void A_send_key_row_takes_a_SendKeys_value_without_calling_it_an_error(string label)
	{
		var spec = SpecFor(label);

		Assert.True(spec.AllowsSendKeysSyntax);
		Assert.Null(HotkeyValidator.Validate(SendKeysValue, spec.AllowsSendKeysSyntax));
	}

	[Theory]
	[InlineData("Toggle microphone mute")]
	[InlineData("Speech to text")]
	[InlineData("Speak clipboard")]
	public void A_row_Mutation_claims_from_Windows_still_rejects_one(string label)
	{
		// The other direction matters just as much: a shortcut claimed from Windows has to be a
		// chord, and letting SendKeys text through there would fail at registration instead of
		// in the box, where the user can see it.
		var spec = SpecFor(label);

		Assert.False(spec.AllowsSendKeysSyntax);
		Assert.NotNull(HotkeyValidator.Validate(SendKeysValue, spec.AllowsSendKeysSyntax));
	}

	[Fact]
	public void Those_two_are_the_only_rows_that_accept_SendKeys_syntax()
	{
		Assert.Equal(
			new[] { SendKeyAfterOcr, SendKeyAfterTranscription },
			CoreHotkeys.All.Where(s => s.AllowsSendKeysSyntax).Select(s => s.Label).ToArray());
	}

	[Fact]
	public void A_row_accepts_SendKeys_syntax_when_and_only_when_it_is_not_registered()
	{
		Assert.All(CoreHotkeys.All,
			spec => Assert.Equal(!spec.Registers, spec.AllowsSendKeysSyntax));
	}

	[Fact]
	public void An_ordinary_chord_is_still_accepted_on_every_row()
	{
		Assert.All(CoreHotkeys.All,
			spec => Assert.Null(HotkeyValidator.Validate("Ctrl+V", spec.AllowsSendKeysSyntax)));
	}

	[Fact]
	public void Only_the_send_key_hold_and_voice_settings_rows_may_be_left_blank()
	{
		// A blank registered shortcut would leave an action with no way to reach it. The two
		// "Send key after" rows are optional, and the two hold-to-talk rows are turned off by
		// clearing them, because the toggle shortcuts still reach dictation (issue #467). The
		// voice settings command is turned off the same way (issue #478).
		Assert.Equal(
			new[] { SendKeyAfterOcr, CoreHotkeys.HoldToDictateLabel, CoreHotkeys.HoldToDictateWithLlmLabel, CoreHotkeys.VoiceSettingsCommandLabel, SendKeyAfterTranscription },
			CoreHotkeys.All.Where(s => s.AllowEmpty).Select(s => s.Label).ToArray());
	}

	[Theory]
	[InlineData(CoreHotkeys.HoldToDictateLabel, "ALT+E")]
	[InlineData(CoreHotkeys.HoldToDictateWithLlmLabel, "ALT+U")]
	public void The_hold_rows_are_claimed_have_a_default_and_explain_themselves(string label, string expectedDefault)
	{
		var spec = SpecFor(label);

		Assert.True(spec.Registers);
		Assert.Equal(expectedDefault, spec.Default);
		Assert.False(string.IsNullOrWhiteSpace(spec.HelpText));
	}

	[Fact]
	public void The_voice_settings_row_is_main_window_only_claims_its_chord_and_explains_itself()
	{
		// Claims its chord so a global shortcut on Alt+A is flagged as a clash, but takes no
		// SendKeys syntax: it is pressed, not typed out (issue #478).
		var spec = SpecFor(CoreHotkeys.VoiceSettingsCommandLabel);

		Assert.True(spec.MainWindowOnly);
		Assert.True(spec.Registers);
		Assert.False(spec.AllowsSendKeysSyntax);
		Assert.Equal("ALT+A", spec.Default);
		Assert.Equal("Voice settings command", spec.SpokenName);
		Assert.Contains("main window", spec.HelpText);
	}

	[Fact]
	public void Only_the_voice_settings_row_is_main_window_only()
	{
		Assert.Equal(
			new[] { CoreHotkeys.VoiceSettingsCommandLabel },
			CoreHotkeys.All.Where(s => s.MainWindowOnly).Select(s => s.Label).ToArray());
	}
}
