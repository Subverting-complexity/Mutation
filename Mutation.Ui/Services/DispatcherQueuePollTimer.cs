using Microsoft.UI.Dispatching;
using Mutation.Ui.Core;
using System;

namespace Mutation.Ui.Services;

/// <summary>
/// An <see cref="IPollTimer"/> on a <see cref="DispatcherQueueTimer"/>, so each tick runs on
/// the UI thread, where the hold-to-talk controller and the recording state live.
/// </summary>
/// <remarks>
/// Held in a <see cref="SingleTimerSlot{TTimer}"/>, so a second start stops the first timer
/// before making the next one, and no forgotten timer is left polling the keyboard.
/// </remarks>
internal sealed class DispatcherQueuePollTimer : IPollTimer, IDisposable
{
	private readonly DispatcherQueue _dispatcherQueue;
	private readonly SingleTimerSlot<DispatcherQueueTimer> _slot;
	private TimeSpan _interval;
	private Action? _tick;

	public DispatcherQueuePollTimer(DispatcherQueue dispatcherQueue)
	{
		_dispatcherQueue = dispatcherQueue ?? throw new ArgumentNullException(nameof(dispatcherQueue));
		_slot = new SingleTimerSlot<DispatcherQueueTimer>(
			create: () =>
			{
				var timer = _dispatcherQueue.CreateTimer();
				timer.Interval = _interval;
				timer.IsRepeating = true;
				timer.Tick += Timer_Tick;
				return timer;
			},
			start: timer => timer.Start(),
			stop: timer =>
			{
				timer.Tick -= Timer_Tick;
				timer.Stop();
			});
	}

	public void Start(TimeSpan interval, Action tick)
	{
		_interval = interval;
		_tick = tick ?? throw new ArgumentNullException(nameof(tick));
		_slot.Restart();
	}

	public void Stop() => _slot.Stop();

	public void Dispose() => _slot.Dispose();

	private void Timer_Tick(DispatcherQueueTimer sender, object args) => _tick?.Invoke();
}
