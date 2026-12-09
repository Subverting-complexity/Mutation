using Mutation.Ui.Core;

namespace Mutation.Tests;

/// <summary>
/// Stands in for the window behind the hold-to-talk controller and writes down each call.
/// The microphone wait and the start can be held open with a task source, to test what
/// happens while they are still running.
/// </summary>
internal sealed class FakeHoldDictationHost : IHoldDictationHost
{
	/// <summary>What a toggle press would do while nothing is recording.</summary>
	public DictationPressAction BusyWith { get; set; } = DictationPressAction.StartRecording;

	public DictationPressAction NextPressAction =>
		IsRecording ? DictationPressAction.StopAndTranscribe : BusyWith;

	public bool IsRecording { get; set; }

	public bool ServiceSelected { get; set; } = true;

	/// <summary>When set, the microphone wait lasts until this completes.</summary>
	public TaskCompletionSource<bool>? MicrophoneWait { get; set; }

	/// <summary>When set, opening the microphone lasts until this completes.</summary>
	public TaskCompletionSource? StartGate { get; set; }

	/// <summary>False to make the start fail the way the real one does: reported, not thrown.</summary>
	public bool StartOpensMicrophone { get; set; } = true;

	public CancellationToken LastHoldReleasedToken { get; private set; }

	public int StartCount { get; private set; }

	public List<bool> StartFlags { get; } = new();

	public List<bool> StopFlags { get; } = new();

	public int DiscardCount { get; private set; }

	public List<bool> TogglePresses { get; } = new();

	public List<string> Failures { get; } = new();

	public Task<bool> EnsureServiceSelectedAsync() => Task.FromResult(ServiceSelected);

	public Task<bool> WaitForMicrophoneAsync(CancellationToken holdReleased)
	{
		LastHoldReleasedToken = holdReleased;
		if (MicrophoneWait is null)
			return Task.FromResult(true);

		// As the real wait does: a released hold ends the wait at once, with nothing to start.
		holdReleased.Register(() => MicrophoneWait.TrySetResult(false));
		return MicrophoneWait.Task;
	}

	public async Task StartRecordingAsync(bool useLlmProcessing)
	{
		StartCount++;
		StartFlags.Add(useLlmProcessing);
		if (StartGate is not null)
			await StartGate.Task;
		IsRecording = StartOpensMicrophone;
	}

	public Task StopAndTranscribeAsync(bool useLlmProcessing)
	{
		StopFlags.Add(useLlmProcessing);
		IsRecording = false;
		return Task.CompletedTask;
	}

	public Task DiscardRecordingAsync()
	{
		DiscardCount++;
		IsRecording = false;
		return Task.CompletedTask;
	}

	public Task PressToggleAsync(bool useLlmProcessing)
	{
		TogglePresses.Add(useLlmProcessing);
		return Task.CompletedTask;
	}

	public void ReportFailure(string message) => Failures.Add(message);
}
