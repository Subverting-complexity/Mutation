namespace Mutation.Ui.Core;

/// <summary>
/// What the user is told when a hold-to-talk press ends without a transcript.
/// </summary>
public static class HoldToTalkMessages
{
	public const string TooShort = "Too short to record. Hold the shortcut down while you speak.";

	public const string CancelledBeforeMicrophone = "Recording cancelled. You let go before the microphone was ready.";
}
