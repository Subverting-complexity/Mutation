namespace CognitiveSupport.VoiceSettings;

/// <summary>
/// Marks a text setting that holds a keyboard shortcut (issue #476). The voice settings
/// command checks that a new value parses as a shortcut and does not clash with another one.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class HotkeySettingAttribute : Attribute
{
	/// <summary>
	/// True for a shortcut Mutation claims from Windows. False for a key Mutation types out
	/// to the app in front, such as "Send key after OCR", which may also use SendKeys syntax.
	/// </summary>
	public bool Registers { get; set; } = true;

	/// <summary>
	/// False for a sent key that the app never compares with the other shortcuts, such as
	/// the "To" side of a hotkey route.
	/// </summary>
	public bool CheckClashes { get; set; } = true;

	/// <summary>
	/// True for a shortcut that works only while Mutation's main window has focus, such as
	/// the voice settings command (issue #478). It is never registered with Windows, but it
	/// still claims its chord, so it is checked against the global shortcuts and against the
	/// main window's access keys.
	/// </summary>
	public bool MainWindowOnly { get; set; }
}
