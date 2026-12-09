using System.IO;
using System.Linq;
using CognitiveSupport;
using Mutation.Ui.Services;
using Mutation.Ui.Views.SettingsUi;
using Newtonsoft.Json;
using Xunit;

namespace Mutation.Tests;

// At every startup a Deepgram or Microsoft prompt with a keyterms: line becomes a plain list
// of the same terms, and anything else in it goes, because those providers never sent it
// (issue #465).
[Collection(ErrorLoggerCollection.Name)]
public class KeytermPromptNormalizerTests
{
	private const string DefaultPrompt = SettingsDefaults.Speech.DefaultServicePrompt;

	private static SpeechToTextServiceSettings Service(SpeechToTextProviders provider, string? prompt) =>
		new() { Name = "s", Provider = provider, SpeechToTextPrompt = prompt };

	private static string? Normalized(SpeechToTextProviders provider, string? prompt, out bool changed)
	{
		var service = Service(provider, prompt);
		changed = KeytermPromptNormalizer.Normalize(new[] { service }, DefaultPrompt);
		return service.SpeechToTextPrompt;
	}

	[Theory]
	[InlineData(SpeechToTextProviders.Deepgram)]
	[InlineData(SpeechToTextProviders.Microsoft)]
	public void PrefixedLine_IsRewrittenAsAPlainList(SpeechToTextProviders provider)
	{
		Assert.Equal("Dr. Bosch, Mutation, WinUI", Normalized(provider, "keyterms: Dr. Bosch, Mutation, WinUI.", out bool changed));
		Assert.True(changed);
	}

	[Fact]
	public void ProseAroundThePrefixedLine_IsDropped()
	{
		string prompt = "Transcribe carefully.\r\nkeyterms: Kobus,  Piro \r\nIgnore background noise.";

		Assert.Equal("Kobus, Piro", Normalized(SpeechToTextProviders.Deepgram, prompt, out _));
	}

	// WinUI text boxes store a line break as a bare \r.
	[Fact]
	public void ProseAroundThePrefixedLine_IsDropped_WithBareCarriageReturns()
	{
		string prompt = "Transcribe carefully.\rkeyterms: Kobus, Piro\rThanks.";

		Assert.Equal("Kobus, Piro", Normalized(SpeechToTextProviders.Deepgram, prompt, out _));
	}

	// A last term with its own full stop keeps it: the rewrite adds the line-closing one.
	[Fact]
	public void LastTermEndingInAFullStop_KeepsIt()
	{
		Assert.Equal("Mutation, Inc..", Normalized(SpeechToTextProviders.Deepgram, "keyterms: Mutation, Inc..", out bool changed));
		Assert.True(changed);
	}

	// A rewrite that would send different terms is not saved: here the plain list would
	// still carry a keyterms: label and send only "b".
	[Fact]
	public void RewriteThatWouldChangeTheTerms_IsNotSaved()
	{
		Assert.Equal("keyterms: a, keyterms: b", Normalized(SpeechToTextProviders.Deepgram, "keyterms: a, keyterms: b", out bool changed));
		Assert.False(changed);
	}

	[Fact]
	public void DeepgramKeytermsLabel_IsRewrittenToo()
	{
		Assert.Equal("Adrienne, Kobus", Normalized(SpeechToTextProviders.Microsoft, "Deepgram Keyterms: Adrienne, Kobus", out _));
	}

	[Theory]
	[InlineData("Hello.\nKEYTERMS: Dr. Bosch, Mutation , WinUI.")]
	[InlineData("keyterms: Mutation, Inc..")]
	[InlineData("keyterms: Mutation, Inc.")]
	[InlineData("Hi\rkeyterms: Kobus, Piro\rThanks.")]
	public void RewrittenPrompt_SendsTheSameTerms(string prompt)
	{

		string rewritten = Normalized(SpeechToTextProviders.Deepgram, prompt, out _)!;

		Assert.Equal(KeytermParser.Parse(prompt), KeytermParser.Parse(rewritten));
	}

	[Theory]
	[InlineData("Adrienne, Kobus, Mutation")]
	[InlineData("Adrienne\r\nKobus")]
	[InlineData("")]
	[InlineData(null)]
	public void PromptWithNoKeytermsLine_IsLeftAlone(string? prompt)
	{
		Assert.Equal(prompt, Normalized(SpeechToTextProviders.Deepgram, prompt, out bool changed));
		Assert.False(changed);
	}

	[Fact]
	public void OpenAiService_IsLeftAlone()
	{
		Assert.Equal("keyterms: Kobus, Piro", Normalized(SpeechToTextProviders.OpenAi, "keyterms: Kobus, Piro", out bool changed));
		Assert.Equal(DefaultPrompt, Normalized(SpeechToTextProviders.OpenAi, DefaultPrompt, out _));
		Assert.False(changed);
	}

	// Before this story the default sentence sent nothing to these providers; read as a
	// list now, it would send "Hello" and the rest as terms.
	[Theory]
	[InlineData(SpeechToTextProviders.Deepgram)]
	[InlineData(SpeechToTextProviders.Microsoft)]
	public void LeftoverOpenAiDefaultPrompt_IsEmptied(SpeechToTextProviders provider)
	{
		Assert.Equal(string.Empty, Normalized(provider, DefaultPrompt + " ", out bool changed));
		Assert.True(changed);
	}

	[Fact]
	public void RunningTwice_GivesTheSameResult()
	{
		var services = new[]
		{
			Service(SpeechToTextProviders.Deepgram, "Be careful.\nkeyterms: Kobus, Piro."),
			Service(SpeechToTextProviders.Microsoft, DefaultPrompt),
			Service(SpeechToTextProviders.OpenAi, "keyterms: Kobus"),
		};

		Assert.True(KeytermPromptNormalizer.Normalize(services, DefaultPrompt));
		var first = services.Select(s => s.SpeechToTextPrompt).ToArray();

		Assert.False(KeytermPromptNormalizer.Normalize(services, DefaultPrompt));
		Assert.Equal(first, services.Select(s => s.SpeechToTextPrompt).ToArray());
		Assert.Equal(new[] { "Kobus, Piro", "", "keyterms: Kobus" }, first);
	}

	// --- Through the settings load ---

	private static string SettingsJson(SpeechToTextProviders provider, string prompt) =>
		JsonConvert.SerializeObject(new Settings
		{
			SpeechToTextSettings = new SpeechToTextSettings
			{
				ActiveSpeechToTextService = "s",
				Services = new[] { Service(provider, prompt) },
			},
		});

	[Fact]
	public void Load_RewritesAndSavesAKeytermsPrompt()
	{
		using var file = new TempSettingsFile("keyterms-rewrite", SettingsJson(SpeechToTextProviders.Deepgram, "Hi.\nkeyterms: Kobus, Piro"));

		var loaded = new SettingsManager(file.FilePath).LoadAndEnsureSettings();

		Assert.Equal("Kobus, Piro", loaded.SpeechToTextSettings!.Services![0].SpeechToTextPrompt);
		var saved = JsonConvert.DeserializeObject<Settings>(File.ReadAllText(file.FilePath))!;
		Assert.Equal("Kobus, Piro", saved.SpeechToTextSettings!.Services![0].SpeechToTextPrompt);
	}

	[Fact]
	public void Load_DoesNotRefillABlankDeepgramPromptWithTheOpenAiDefault()
	{
		using var file = new TempSettingsFile("keyterms-blank", SettingsJson(SpeechToTextProviders.Deepgram, ""));

		var loaded = new SettingsManager(file.FilePath).LoadAndEnsureSettings();

		Assert.True(string.IsNullOrEmpty(loaded.SpeechToTextSettings!.Services![0].SpeechToTextPrompt));
	}

	[Fact]
	public void EnsureSettings_ReportsNoChangeForAPlainList()
	{
		using var file = new TempSettingsFile("keyterms-plain", "{}");
		var manager = new SettingsManager(file.FilePath);
		var settings = manager.LoadAndEnsureSettings();
		settings.SpeechToTextSettings!.Services = new[] { Service(SpeechToTextProviders.Microsoft, "Kobus, Piro") };

		Assert.False(manager.EnsureSettings(settings, isNewFile: false));
		Assert.Equal("Kobus, Piro", settings.SpeechToTextSettings.Services[0].SpeechToTextPrompt);
	}
}
