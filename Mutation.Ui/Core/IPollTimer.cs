using System;

namespace Mutation.Ui.Core;

/// <summary>
/// A repeating timer that runs its callback on the UI thread. Behind an interface so the
/// hold-to-talk controller can be ticked by hand in tests.
/// </summary>
public interface IPollTimer
{
	/// <summary>Starts ticking every <paramref name="interval"/>, replacing any earlier start.</summary>
	void Start(TimeSpan interval, Action tick);

	/// <summary>Stops ticking. A no-op when it is not running.</summary>
	void Stop();
}
