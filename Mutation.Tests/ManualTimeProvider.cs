namespace Mutation.Tests;

/// <summary>
/// A clock that only moves when a test moves it, for code that measures elapsed time with
/// <see cref="TimeProvider.GetTimestamp"/>.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
	private long _ticks;

	public override long TimestampFrequency => TimeSpan.TicksPerSecond;

	public override long GetTimestamp() => _ticks;

	public void Advance(TimeSpan by) => _ticks += by.Ticks;

	public void AdvanceMilliseconds(int milliseconds) => Advance(TimeSpan.FromMilliseconds(milliseconds));
}
