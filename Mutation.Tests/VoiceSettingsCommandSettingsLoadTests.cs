using CognitiveSupport;
using Mutation.Ui.Services;

namespace Mutation.Tests;

/// <summary>
/// How the voice settings command's two settings load (issue #478). A file written before the
/// feature gets Alt+A and the default model; a shortcut the user cleared stays cleared,
/// because blank is how the command is turned off.
/// </summary>
[Collection(ErrorLoggerCollection.Name)]
public class VoiceSettingsCommandSettingsLoadTests : IDisposable
{
	private readonly string _recordingsDirectory = Directory.CreateTempSubdirectory("mutation-voice-").FullName;
	private readonly List<TempSettingsFile> _files = new();

	public void Dispose()
	{
		foreach (var file in _files)
			file.Dispose();
		try { Directory.Delete(_recordingsDirectory, recursive: true); } catch { /* best-effort cleanup */ }
	}

	private Settings Load(string speechSettingsJson)
	{
		string tempDirectory = _recordingsDirectory.Replace("\\", "\\\\");
		var file = new TempSettingsFile("voice", "{ \"SpeechToTextSettings\": { \"TempDirectory\": \"" + tempDirectory + "\"" + speechSettingsJson + " } }");
		_files.Add(file);
		return new SettingsManager(file.FilePath).LoadAndEnsureSettings();
	}

	[Fact]
	public void A_file_from_before_the_feature_gets_Alt_A_and_no_model_of_its_own()
	{
		var settings = Load(string.Empty);

		Assert.Equal("ALT+A", settings.SpeechToTextSettings!.VoiceSettingsCommandHotKey);
		Assert.Null(settings.LlmSettings!.SettingsCommandModelName);
	}

	[Fact]
	public void A_cleared_shortcut_stays_cleared()
	{
		var settings = Load(", \"VoiceSettingsCommandHotKey\": null");

		Assert.Null(settings.SpeechToTextSettings!.VoiceSettingsCommandHotKey);
	}
}
