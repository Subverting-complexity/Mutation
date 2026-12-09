namespace Mutation.Ui.Core;

/// <summary>
/// What one poll of a hold shortcut's keys found.
/// </summary>
public enum KeyHoldReading
{
	/// <summary>At least one key of the shortcut is still down.</summary>
	Held,

	/// <summary>Every key of the shortcut is up.</summary>
	Released,

	/// <summary>
	/// Windows could not say. Treated as a release: a recording that cannot tell whether it
	/// should still be running must not run on, for example behind a locked screen.
	/// </summary>
	Unknown,
}
