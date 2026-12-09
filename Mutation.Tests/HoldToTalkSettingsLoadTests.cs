using CognitiveSupport;
using Mutation.Ui.Services;

namespace Mutation.Tests;

/// <summary>
/// How the hold-to-talk settings load (issue #467). A file written before the feature gets the
/// defaults; a shortcut the user cleared stays cleared, because blank is how it is turned off.
/// </summary>
[Collection(ErrorLoggerCollection.Name)]
public class HoldToTalkSettingsLoadTests : IDisposable
{
	private readonly string _recordingsDirectory = Directory.CreateTempSubdirectory("mutation-hold-").FullName;
	private readonly List<TempSettingsFile> _files = new();

	public void Dispose()
	{
		foreach (var file in _files)
			file.Dispose();
		try { Directory.Delete(_recordingsDirectory, recursive: true); } catch { /* best-effort cleanup */ }
	}

	private SpeechToTextSettings Load(string speechSettingsJson)
	{
		string tempDirectory = _recordingsDirectory.Replace("\\", "\\\\");
		var file = new TempSettingsFile("hold", "{ \"SpeechToTextSettings\": { \"TempDirectory\": \"" + tempDirectory + "\"" + speechSettingsJson + " } }");
		_files.Add(file);
		return new SettingsManager(file.FilePath).LoadAndEnsureSettings().SpeechToTextSettings!;
	}

	[Fact]
	public void A_file_from_before_the_feature_gets_the_defaults()
	{
		var stt = Load(string.Empty);

		Assert.Equal("ALT+E", stt.HoldToDictateHotKey);
		Assert.Equal("ALT+U", stt.HoldToDictateWithLlmProcessingHotKey);
		Assert.Equal(300, stt.HoldReleaseDelayMilliseconds);
		Assert.Equal(500, stt.HoldMinimumMilliseconds);
	}

	[Fact]
	public void A_cleared_shortcut_stays_cleared()
	{
		var stt = Load(", \"HoldToDictateHotKey\": null, \"HoldToDictateWithLlmProcessingHotKey\": \"\"");

		Assert.Null(stt.HoldToDictateHotKey);
		Assert.Equal(string.Empty, stt.HoldToDictateWithLlmProcessingHotKey);
	}

	[Fact]
	public void Timings_outside_the_range_are_pulled_back_in()
	{
		var stt = Load(", \"HoldReleaseDelayMilliseconds\": 99999, \"HoldMinimumMilliseconds\": -20");

		Assert.Equal(2000, stt.HoldReleaseDelayMilliseconds);
		Assert.Equal(0, stt.HoldMinimumMilliseconds);
	}
}
