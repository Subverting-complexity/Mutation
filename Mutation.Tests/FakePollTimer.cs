using Mutation.Ui.Core;

namespace Mutation.Tests;

/// <summary>
/// A poll timer that ticks only when the test calls <see cref="Fire"/>.
/// </summary>
internal sealed class FakePollTimer : IPollTimer
{
	private Action? _tick;

	public bool IsRunning { get; private set; }

	public TimeSpan Interval { get; private set; }

	public int StartCount { get; private set; }

	public void Start(TimeSpan interval, Action tick)
	{
		Interval = interval;
		_tick = tick;
		IsRunning = true;
		StartCount++;
	}

	public void Stop() => IsRunning = false;

	/// <summary>One tick, as the real timer would deliver it. Nothing when stopped.</summary>
	public void Fire()
	{
		if (IsRunning)
			_tick?.Invoke();
	}
}
