using CognitiveSupport;
using Mutation.Ui.Services;

namespace Mutation.Tests;

// Issue #475: the speech services are now rebuilt from the settings after a save, so the
// rules startup always applied — skip a service with no key, keep the listed order and
// names — must hold every time they are built.
public class SpeechToTextServiceFactoryTests
{
	[Fact]
	public void ServicesWithKeys_AreBuiltInOrder_WithTheirNames()
	{
		var settings = SettingsWith(
			keys: new ApiKeys { OpenAiApiKey = "sk-test", MicrosoftApiKey = "ms-test" },
			Service("Whisper", SpeechToTextProviders.OpenAi, baseDomain: "https://api.openai.com/"),
			Service("Microsoft", SpeechToTextProviders.Microsoft, baseDomain: "https://example.cognitiveservices.azure.com"),
			Service("Proxy", SpeechToTextProviders.OpenAi, baseDomain: ""));

		var services = SpeechToTextServiceFactory.Create(settings);

		Assert.Equal(["Whisper", "Microsoft", "Proxy"], services.Select(s => s.ServiceName));
		Assert.IsType<OpenAiSpeechToTextService>(services[0]);
		Assert.IsType<MicrosoftSpeechToTextService>(services[1]);
		Assert.IsType<OpenAiSpeechToTextService>(services[2]);
	}

	[Fact]
	public void ServicesWithNoKey_AreSkipped()
	{
		var settings = SettingsWith(
			keys: new ApiKeys { OpenAiApiKey = "sk-test", DeepgramApiKey = "<placeholder>", MicrosoftApiKey = "" },
			Service("Whisper", SpeechToTextProviders.OpenAi),
			Service("Deepgram", SpeechToTextProviders.Deepgram),
			Service("Microsoft", SpeechToTextProviders.Microsoft));

		var services = SpeechToTextServiceFactory.Create(settings);

		Assert.Equal(["Whisper"], services.Select(s => s.ServiceName));
	}

	[Fact]
	public void APerServiceKey_StandsInForAMissingCentralKey()
	{
		var microsoft = Service("Microsoft", SpeechToTextProviders.Microsoft, baseDomain: "https://example.cognitiveservices.azure.com");
		microsoft.ApiKey = "ms-override";
		var settings = SettingsWith(keys: new ApiKeys(), microsoft);

		var services = SpeechToTextServiceFactory.Create(settings);

		Assert.Equal(["Microsoft"], services.Select(s => s.ServiceName));
	}

	[Fact]
	public void DeepgramWithAKey_IsBuilt()
	{
		var settings = SettingsWith(
			keys: new ApiKeys { DeepgramApiKey = "dg-test" },
			Service("Deepgram", SpeechToTextProviders.Deepgram));

		var service = Assert.Single(SpeechToTextServiceFactory.Create(settings));

		Assert.IsType<DeepgramSpeechToTextService>(service);
		Assert.Equal("Deepgram", service.ServiceName);
	}

	[Fact]
	public void NoServiceSection_BuildsNothing()
	{
		Assert.Empty(SpeechToTextServiceFactory.Create(new Settings()));
	}

	[Fact]
	public void UnknownProvider_Throws()
	{
		var settings = SettingsWith(keys: new ApiKeys(), Service("Mystery", SpeechToTextProviders.None));

		Assert.Throws<NotSupportedException>(() => SpeechToTextServiceFactory.Create(settings));
	}

	[Fact]
	public void SkippingFailures_LeavesOutOnlyTheBrokenService_AndSaysWhy()
	{
		// Issue #480: at startup one broken service must not take the others down with it.
		var settings = SettingsWith(
			keys: new ApiKeys { OpenAiApiKey = "sk-test" },
			Service("Whisper", SpeechToTextProviders.OpenAi, baseDomain: "https://api.openai.com/"),
			Service("Broken proxy", SpeechToTextProviders.OpenAi, baseDomain: "not a web address"),
			Service("Mystery", SpeechToTextProviders.None),
			Service("Proxy", SpeechToTextProviders.OpenAi, baseDomain: ""));
		var failures = new List<(string Name, Exception Error)>();

		var services = SpeechToTextServiceFactory.CreateSkippingFailures(
			settings,
			(service, ex) => failures.Add((service.Name ?? string.Empty, ex)));

		Assert.Equal(["Whisper", "Proxy"], services.Select(s => s.ServiceName));
		Assert.Equal(["Broken proxy", "Mystery"], failures.Select(f => f.Name));
		Assert.IsType<UriFormatException>(failures[0].Error);
		Assert.IsType<NotSupportedException>(failures[1].Error);
	}

	[Fact]
	public void SkippingFailures_StillSkipsAServiceWithNoKey_WithoutReportingIt()
	{
		// A missing key has its own startup warning; it is not a broken setting.
		var settings = SettingsWith(
			keys: new ApiKeys { OpenAiApiKey = "sk-test" },
			Service("Whisper", SpeechToTextProviders.OpenAi),
			Service("Deepgram", SpeechToTextProviders.Deepgram));
		var failures = new List<SpeechToTextServiceSettings>();

		var services = SpeechToTextServiceFactory.CreateSkippingFailures(settings, (service, _) => failures.Add(service));

		Assert.Equal(["Whisper"], services.Select(s => s.ServiceName));
		Assert.Empty(failures);
	}

	[Fact]
	public void Create_StillThrowsOnABrokenService()
	{
		// A save keeps the list that works rather than dropping the broken service.
		var settings = SettingsWith(
			keys: new ApiKeys { OpenAiApiKey = "sk-test" },
			Service("Broken proxy", SpeechToTextProviders.OpenAi, baseDomain: "not a web address"));

		Assert.Throws<UriFormatException>(() => SpeechToTextServiceFactory.Create(settings));
	}

	private static Settings SettingsWith(ApiKeys keys, params SpeechToTextServiceSettings[] services) => new()
	{
		ApiKeys = keys,
		SpeechToTextSettings = new SpeechToTextSettings { Services = services },
	};

	private static SpeechToTextServiceSettings Service(string name, SpeechToTextProviders provider, string? baseDomain = null) => new()
	{
		Name = name,
		Provider = provider,
		BaseDomain = baseDomain,
		ModelId = provider == SpeechToTextProviders.OpenAi ? "whisper-1" : null,
		TimeoutSeconds = 10,
	};
}
