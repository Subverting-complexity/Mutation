using Mutation.Ui.Core;

namespace Mutation.Tests;

// Issue #475: after a save the main window selects the saved active service at once, and
// shows the first service when the saved one is not there — without saving that fallback.
public class SpeechServiceSelectionPlannerTests
{
	[Fact]
	public void SavedServiceInTheList_IsSelected()
	{
		var selection = SpeechServiceSelectionPlanner.Plan(["Whisper", "Deepgram", "Microsoft"], "Deepgram");

		Assert.Equal(new SpeechServiceSelection(1, FellBack: false), selection);
	}

	[Fact]
	public void SavedServiceMissing_FallsBackToTheFirst()
	{
		// For example a service skipped because its key is missing.
		var selection = SpeechServiceSelectionPlanner.Plan(["Whisper", "Microsoft"], "Deepgram");

		Assert.Equal(new SpeechServiceSelection(0, FellBack: true), selection);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public void NoSavedService_FallsBackToTheFirst(string? saved)
	{
		var selection = SpeechServiceSelectionPlanner.Plan(["Whisper", "Deepgram"], saved);

		Assert.Equal(new SpeechServiceSelection(0, FellBack: true), selection);
	}

	[Fact]
	public void EmptyList_SelectsNothing()
	{
		var selection = SpeechServiceSelectionPlanner.Plan([], "Whisper");

		Assert.Equal(new SpeechServiceSelection(null, FellBack: false), selection);
	}

	[Fact]
	public void RenamedService_IsFoundByItsNewName()
	{
		// The Settings dialog follows a rename of the active service, so the saved name is
		// the new one by the time the window resyncs.
		var selection = SpeechServiceSelectionPlanner.Plan(["Whisper", "Deepgram Nova"], "Deepgram Nova");

		Assert.Equal(new SpeechServiceSelection(1, FellBack: false), selection);
	}

	[Fact]
	public void NameMatch_IsExact()
	{
		// Matched as the window always has: a name differing only in case is another service.
		var selection = SpeechServiceSelectionPlanner.Plan(["whisper", "Whisper"], "Whisper");

		Assert.Equal(new SpeechServiceSelection(1, FellBack: false), selection);
	}
}
