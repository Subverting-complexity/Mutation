using Mutation.Ui.Core;

namespace Mutation.Tests;

/// <summary>
/// A keyboard a test presses and lets go of. Every key starts up.
/// </summary>
internal sealed class FakeKeyStateProbe : IKeyStateProbe
{
	public const int Alt = 0x12;
	public const int E = 0x45;

	private readonly Dictionary<int, bool?> _keys = new();

	public bool? IsDown(int virtualKey) =>
		_keys.TryGetValue(virtualKey, out bool? down) ? down : false;

	public void Press(params int[] keys)
	{
		foreach (int key in keys)
			_keys[key] = true;
	}

	public void Release(params int[] keys)
	{
		foreach (int key in keys)
			_keys[key] = false;
	}

	public void ReleaseAll() => _keys.Clear();

	/// <summary>The key's state cannot be read, as behind a locked screen.</summary>
	public void MakeUnreadable(int key) => _keys[key] = null;
}
