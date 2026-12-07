using CognitiveSupport;
using Mutation.Ui.Services;
using Xunit;

namespace Mutation.Tests;

/// <summary>
/// Issue #460: a 32-character Azure key matches none of the <c>sk-</c>, <c>Bearer</c> or
/// <c>Token</c> patterns, so only registering it as a secret keeps it out of
/// <c>Mutation_Errors.log</c>. This loads a real settings file and checks the key that
/// came out of it is redacted.
/// </summary>
[Collection(ErrorLoggerCollection.Name)]
public class MicrosoftKeyRedactionTests
{
	private const string AzureKey = "a1b2c3d4e5f60718293a4b5c6d7e8f90";

	[Fact]
	public void AnAzureKeyIsNotCaughtByThePatternsAlone()
	{
		ErrorLogger.RegisterSecretValues(null);

		Assert.Contains(AzureKey, ErrorLogger.RedactSecrets($"Ocp-Apim-Subscription-Key: {AzureKey}"));
	}

	[Fact]
	public void TheMicrosoftKeyFromSettingsIsRedacted()
	{
		ErrorLogger.RegisterSecretValues(null);
		string json = $$"""
		{
			"ApiKeys": { "MicrosoftApiKey": "{{AzureKey}}" },
			"SpeechToTextSettings": { "Services": [] }
		}
		""";

		using var file = new TempSettingsFile("microsoft-key", json);
		new SettingsManager(file.FilePath).LoadAndEnsureSettings();

		string result = ErrorLogger.RedactSecrets($"request failed, Ocp-Apim-Subscription-Key: {AzureKey}");
		Assert.DoesNotContain(AzureKey, result);

		ErrorLogger.RegisterSecretValues(null);
	}

	[Fact]
	public void AMissingMicrosoftKeyIsFilledWithThePlaceholder()
	{
		using var file = new TempSettingsFile("microsoft-key", """{ "SpeechToTextSettings": { "Services": [] } }""");

		var settings = new SettingsManager(file.FilePath).LoadAndEnsureSettings();

		Assert.Equal(Mutation.Ui.Views.SettingsUi.SettingsDefaults.PlaceholderValue, settings.ApiKeys!.MicrosoftApiKey);
		ErrorLogger.RegisterSecretValues(null);
	}
}
