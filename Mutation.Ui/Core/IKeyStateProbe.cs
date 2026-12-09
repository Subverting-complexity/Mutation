namespace Mutation.Ui.Core;

/// <summary>
/// Asks whether one key is down right now. Behind an interface so the hold-to-talk rules can
/// be tested with keys a test presses and lets go of.
/// </summary>
public interface IKeyStateProbe
{
	/// <summary>
	/// True when <paramref name="virtualKey"/> is down, false when it is up, and null when
	/// the answer cannot be had.
	/// </summary>
	bool? IsDown(int virtualKey);
}
