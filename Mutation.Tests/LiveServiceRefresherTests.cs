using CognitiveSupport;
using Mutation.Ui.Services;

namespace Mutation.Tests;

// Issue #475: after a save, every provider service whose settings changed is rebuilt, the
// rest keep their instance, and a rebuild that fails leaves the working service in place
// and is reported. Issue #480: the same holds for a service that fails at startup.
public class LiveServiceRefresherTests
{
	[Fact]
	public void AnAddedSpeechService_AppearsAfterRefresh()
	{
		var settings = Sample();
		var refresher = RealRefresher(settings, new List<(string, Exception)>());
		Assert.Equal(["Whisper"], refresher.SpeechServices.Select(s => s.ServiceName));

		settings.SpeechToTextSettings!.Services =
		[
			.. settings.SpeechToTextSettings.Services!,
			new SpeechToTextServiceSettings { Name = "Whisper proxy", Provider = SpeechToTextProviders.OpenAi, ModelId = "whisper-1" },
		];
		var failed = refresher.RefreshAll();

		Assert.Empty(failed);
		Assert.Equal(["Whisper", "Whisper proxy"], refresher.SpeechServices.Select(s => s.ServiceName));
	}

	[Fact]
	public void UnchangedSettings_KeepTheSameServiceInstances()
	{
		// The main window compares the speech list by reference to decide whether to re-point
		// its list, so an unrelated save must not hand it a new one.
		var settings = Sample();
		var refresher = RealRefresher(settings, new List<(string, Exception)>());
		var speech = refresher.SpeechServices;
		var llm = refresher.CurrentLlmService;
		var ocr = refresher.CurrentOcrService;

		settings.SpeechToTextSettings!.Services![0].SpeechToTextPrompt = "Names: Zinsser.";
		settings.LlmSettings!.Prompts.Add(new LlmSettings.LlmPrompt { Id = 9, Name = "New" });
		refresher.RefreshAll();

		Assert.Same(speech, refresher.SpeechServices);
		Assert.Same(llm, refresher.CurrentLlmService);
		Assert.Same(ocr, refresher.CurrentOcrService);
	}

	[Fact]
	public async Task ANewLlmModel_ReachesTheLiveService()
	{
		// Real factory, no network: the routing layer answers before any request is sent.
		var settings = Sample();
		var refresher = RealRefresher(settings, new List<(string, Exception)>());
		var live = new LiveLlmService(() => refresher.CurrentLlmService);
		var messages = new List<LlmChatMessage> { new(LlmChatRole.User, "hi") };

		var before = await Assert.ThrowsAsync<InvalidOperationException>(
			() => live.CreateChatCompletion(messages, "claude-opus"));
		Assert.Contains("is not configured", before.Message);

		settings.LlmSettings!.Models.Add(new LlmModelConfig("claude-opus", LlmProvider.Anthropic));
		refresher.RefreshAll();

		var after = await Assert.ThrowsAsync<InvalidOperationException>(
			() => live.CreateChatCompletion(messages, "claude-opus"));
		Assert.Contains("is an Anthropic model", after.Message);
	}

	[Fact]
	public void OnlyTheServiceWhoseSettingsChanged_IsRebuilt()
	{
		var settings = Sample();
		var builds = new BuildCounter();
		var refresher = builds.CreateRefresher(settings, new List<(string, Exception)>());

		settings.AzureComputerVisionSettings!.TimeoutSeconds = 45;
		var failed = refresher.RefreshAll();

		Assert.Empty(failed);
		Assert.Equal(1, builds.Llm);
		Assert.Equal(1, builds.Speech);
		Assert.Equal(2, builds.Ocr);
	}

	[Fact]
	public void AnInvalidBaseDomain_KeepsTheOldSpeechServices_AndIsReported()
	{
		var settings = Sample();
		var logged = new List<(string Source, Exception Error)>();
		var refresher = RealRefresher(settings, logged);
		var before = refresher.SpeechServices;

		settings.SpeechToTextSettings!.Services![0].BaseDomain = "not a web address";
		var failed = refresher.RefreshAll();

		Assert.Equal([LiveServiceRefresher.SpeechArea], failed);
		Assert.Same(before, refresher.SpeechServices);
		var entry = Assert.Single(logged);
		Assert.Contains(LiveServiceRefresher.SpeechArea, entry.Source);
		Assert.IsType<UriFormatException>(entry.Error);
	}

	[Fact]
	public void AFailedRebuild_IsTriedAgainOnTheNextSave()
	{
		var settings = Sample();
		var refresher = RealRefresher(settings, new List<(string, Exception)>());
		settings.SpeechToTextSettings!.Services![0].BaseDomain = "not a web address";
		refresher.RefreshAll();

		settings.SpeechToTextSettings.Services[0].BaseDomain = "https://proxy.example.com/";
		var failed = refresher.RefreshAll();

		Assert.Empty(failed);
	}

	[Fact]
	public void EveryAreaThatFails_IsListed()
	{
		var settings = Sample();
		var builds = new BuildCounter();
		var logged = new List<(string, Exception)>();
		var refresher = builds.CreateRefresher(settings, logged);

		builds.FailFromNowOn = true;
		settings.ApiKeys!.OpenAiApiKey = "sk-changed"; // Read by both the AI and the speech services.
		settings.AzureComputerVisionSettings!.Endpoint = "https://other.example.com";
		var failed = refresher.RefreshAll();

		Assert.Equal(
			[LiveServiceRefresher.LlmArea, LiveServiceRefresher.SpeechArea, LiveServiceRefresher.OcrArea],
			failed);
		Assert.Equal(3, logged.Count);
	}

	// Issue #480: a service that cannot be built from the saved settings at startup does not
	// stop Mutation from starting, is reported, and is built normally once a save fixes it.

	[Fact]
	public void EverythingStarts_NoStartupIssues()
	{
		var refresher = RealRefresher(Sample(), new List<(string, Exception)>());

		Assert.Empty(refresher.StartupIssues);
	}

	[Fact]
	public void AnInvalidBaseDomainAtStartup_StartsWithoutThatService_AndReportsIt()
	{
		var settings = SampleWithBrokenProxy();
		var logged = new List<(string Source, Exception Error)>();

		var refresher = RealRefresher(settings, logged);

		Assert.Equal(["Whisper"], refresher.SpeechServices.Select(s => s.ServiceName));
		var issue = Assert.Single(refresher.StartupIssues);
		Assert.Contains("\"Whisper proxy\"", issue.Description);
		Assert.Contains("web address", issue.Description);
		Assert.Equal(LiveServiceRefresher.SpeechSettingsPage, issue.SettingsPageKey);
		var entry = Assert.Single(logged);
		Assert.Contains("Whisper proxy", entry.Source);
		Assert.IsType<UriFormatException>(entry.Error);
	}

	[Fact]
	public void AfterAStartupFailure_ASaveThatFixesTheValue_BuildsEveryService()
	{
		var settings = SampleWithBrokenProxy();
		var refresher = RealRefresher(settings, new List<(string, Exception)>());

		settings.SpeechToTextSettings!.Services![1].BaseDomain = "https://proxy.example.com/";
		var failed = refresher.RefreshAll();

		Assert.Empty(failed);
		Assert.Equal(["Whisper", "Whisper proxy"], refresher.SpeechServices.Select(s => s.ServiceName));
	}

	[Fact]
	public void AfterAStartupFailure_AnUnrelatedSave_KeepsTheStartedServices_AndWarnsNothing()
	{
		var settings = SampleWithBrokenProxy();
		var refresher = RealRefresher(settings, new List<(string, Exception)>());
		var started = refresher.SpeechServices;

		settings.SpeechToTextSettings!.Services![0].SpeechToTextPrompt = "Names: Zinsser.";
		settings.AzureComputerVisionSettings!.TimeoutSeconds = 45;
		var failed = refresher.RefreshAll();

		Assert.Empty(failed);
		Assert.Same(started, refresher.SpeechServices);
	}

	[Fact]
	public async Task EveryAreaThatFailsAtStartup_IsReported_AndTheStandInsExplainOnUse()
	{
		var settings = Sample();
		var builds = new BuildCounter { FailFromNowOn = true };
		var logged = new List<(string, Exception)>();

		var refresher = builds.CreateRefresher(settings, logged);

		Assert.Equal(
			[LiveServiceRefresher.LlmSettingsPage, LiveServiceRefresher.OcrSettingsPage, LiveServiceRefresher.SpeechSettingsPage],
			refresher.StartupIssues.Select(i => i.SettingsPageKey));
		Assert.All(refresher.StartupIssues, i => Assert.Contains("build failed.", i.Description));
		Assert.Equal(1, builds.SpeechSkippingFailures);
		Assert.Empty(refresher.SpeechServices);
		Assert.Equal(3, logged.Count);

		var llmError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
			refresher.CurrentLlmService.CreateChatCompletion(new List<LlmChatMessage> { new(LlmChatRole.User, "hi") }, "gpt-4.1"));
		Assert.Contains(LiveServiceRefresher.LlmArea, llmError.Message);
		Assert.Contains("build failed.", llmError.Message);

		using var image = new MemoryStream(new byte[] { 1 });
		var ocrError = await Assert.ThrowsAsync<InvalidOperationException>(() =>
			refresher.CurrentOcrService.ExtractText(OcrReadingOrder.TopToBottomColumnAware, image, CancellationToken.None));
		Assert.Contains(LiveServiceRefresher.OcrArea, ocrError.Message);
	}

	[Fact]
	public void AfterAStartupFailure_ASaveThatFixesTheAiSettings_ReplacesTheStandIn()
	{
		var settings = Sample();
		var builds = new BuildCounter { FailFromNowOn = true };
		var refresher = builds.CreateRefresher(settings, new List<(string, Exception)>());
		Assert.IsType<UnavailableLlmService>(refresher.CurrentLlmService);

		builds.FailFromNowOn = false;
		settings.ApiKeys!.AnthropicApiKey = "sk-ant-fixed";
		var failed = refresher.RefreshAll();

		Assert.Empty(failed);
		Assert.IsType<NullLlmService>(refresher.CurrentLlmService);
	}

	[Fact]
	public void Reason_ForABadWebAddress_NamesTheSettingsToCheck()
	{
		string reason = LiveServiceRefresher.Reason(new UriFormatException("Invalid URI: The format of the URI could not be determined."));

		Assert.Contains("Base domain", reason);
		Assert.DoesNotContain("URI", reason);
	}

	[Fact]
	public void Reason_OtherwiseUsesTheErrorText_AsASentence()
	{
		Assert.Equal("The key is empty.", LiveServiceRefresher.Reason(new InvalidOperationException("The key is empty")));
		Assert.Equal("The key is empty.", LiveServiceRefresher.Reason(new InvalidOperationException("The key is empty.")));
	}

	private static Settings SampleWithBrokenProxy()
	{
		var settings = Sample();
		settings.SpeechToTextSettings!.Services =
		[
			.. settings.SpeechToTextSettings.Services!,
			new SpeechToTextServiceSettings
			{
				Name = "Whisper proxy",
				Provider = SpeechToTextProviders.OpenAi,
				BaseDomain = "not a web address",
				ModelId = "whisper-1",
			},
		];
		return settings;
	}

	private static LiveServiceRefresher RealRefresher(Settings settings, List<(string, Exception)> logged) =>
		new(
			settings,
			LlmServiceFactory.Create,
			OcrServiceFactory.Create,
			SpeechToTextServiceFactory.Create,
			SpeechToTextServiceFactory.CreateSkippingFailures,
			(source, ex) => logged.Add((source, ex)));

	private static Settings Sample()
	{
		var llm = new LlmSettings();
		llm.Models.Add(new LlmModelConfig("gpt-4.1", LlmProvider.OpenAI));

		return new Settings
		{
			ApiKeys = new ApiKeys { OpenAiApiKey = "sk-test" },
			LlmSettings = llm,
			AzureComputerVisionSettings = new AzureComputerVisionSettings
			{
				ApiKey = "vision-test",
				Endpoint = "https://vision.example.com",
				TimeoutSeconds = 10,
			},
			SpeechToTextSettings = new SpeechToTextSettings
			{
				ActiveSpeechToTextService = "Whisper",
				Services =
				[
					new SpeechToTextServiceSettings
					{
						Name = "Whisper",
						Provider = SpeechToTextProviders.OpenAi,
						BaseDomain = "https://api.openai.com/",
						ModelId = "whisper-1",
					},
				],
			},
		};
	}

	private sealed class BuildCounter
	{
		public int Llm { get; private set; }
		public int Ocr { get; private set; }
		public int Speech { get; private set; }
		public int SpeechSkippingFailures { get; private set; }
		public bool FailFromNowOn { get; set; }

		public LiveServiceRefresher CreateRefresher(Settings settings, List<(string, Exception)> logged) =>
			new(
				settings,
				_ => { Llm++; ThrowIfFailing(); return new NullLlmService(); },
				_ => { Ocr++; ThrowIfFailing(); return new NullOcrService(); },
				_ => { Speech++; ThrowIfFailing(); return Array.Empty<ISpeechToTextService>(); },
				(_, _) => { SpeechSkippingFailures++; return Array.Empty<ISpeechToTextService>(); },
				(source, ex) => logged.Add((source, ex)));

		private void ThrowIfFailing()
		{
			if (FailFromNowOn)
				throw new InvalidOperationException("build failed");
		}
	}

	private sealed class NullLlmService : ILlmService
	{
		public Task<string> CreateChatCompletion(
			IList<LlmChatMessage> messages,
			string llmModelName,
			LlmRequestOptions? options = null,
			CancellationToken cancellationToken = default) => Task.FromResult(string.Empty);
	}

	private sealed class NullOcrService : IOcrService
	{
		public Task<string> ExtractText(OcrReadingOrder ocrReadingOrder, Stream imageStream, CancellationToken overallCancellationToken) =>
			Task.FromResult(string.Empty);
	}
}
