using System.Threading;
using System.Threading.Tasks;

namespace Mutation.Ui.Core;

/// <summary>
/// What the hold-to-talk controller needs from the window: the same dictation steps the
/// toggle shortcut uses, so a hold recording sounds and behaves exactly like a toggle one.
/// </summary>
public interface IHoldDictationHost
{
	/// <summary>What a toggle press would do right now.</summary>
	DictationPressAction NextPressAction { get; }

	/// <summary>Whether the microphone is recording.</summary>
	bool IsRecording { get; }

	/// <summary>Checks a speech-to-text service is chosen, and tells the user when not.</summary>
	Task<bool> EnsureServiceSelectedAsync();

	/// <summary>
	/// Waits, with the toggle's beep and message, for a microphone that is not ready yet.
	/// Returns false when nothing should start, including when <paramref name="holdReleased"/>
	/// is cancelled because the keys were let go.
	/// </summary>
	Task<bool> WaitForMicrophoneAsync(CancellationToken holdReleased);

	/// <summary>Opens the microphone, with the start beep.</summary>
	Task StartRecordingAsync(bool useLlmProcessing);

	/// <summary>Stops the recording and delivers its transcript, as a toggle stop does.</summary>
	Task StopAndTranscribeAsync(bool useLlmProcessing);

	/// <summary>Stops the recording and throws it away, without transcribing.</summary>
	Task DiscardRecordingAsync();

	/// <summary>Does what a press of the toggle shortcut would do now.</summary>
	Task PressToggleAsync(bool useLlmProcessing);

	/// <summary>Plays the failure beep and shows <paramref name="message"/>.</summary>
	void ReportFailure(string message);
}
