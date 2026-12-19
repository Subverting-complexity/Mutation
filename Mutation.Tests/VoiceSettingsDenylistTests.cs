using System.Reflection;
using System.Text.RegularExpressions;
using CognitiveSupport;
using CognitiveSupport.VoiceSettings;
using Mutation.Ui.Core;
using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>
/// The voice settings command sends settings to an AI model, so a missed mark on one
/// property would put an API key into a prompt. These tests walk the whole settings model
/// rather than a hand-kept list, so a property added later is covered the day it is added
/// (issue #476).
/// </summary>
public class VoiceSettingsDenylistTests
{
	// "Key" on its own suggests a secret, but "HotKey" and "Hotkey" are shortcuts.
	private static readonly Regex SecretName = new("(?<!hot)key|secret|token|password", RegexOptions.IgnoreCase);

	[Fact]
	public void EveryPropertyWhoseNameSuggestsASecret_IsDenied()
	{
		var unmarked = AllProperties()
			.Where(d => SecretName.IsMatch(d.Name) && !d.IsDenied)
			.Select(d => $"{d.Property.DeclaringType!.Name}.{d.Name}")
			.ToList();

		Assert.True(unmarked.Count == 0, "Not marked [VoiceDenied]: " + string.Join(", ", unmarked));
	}

	[Theory]
	[InlineData(typeof(ApiKeys), nameof(ApiKeys.OpenAiApiKey))]
	[InlineData(typeof(ApiKeys), nameof(ApiKeys.AnthropicApiKey))]
	[InlineData(typeof(ApiKeys), nameof(ApiKeys.DeepgramApiKey))]
	[InlineData(typeof(ApiKeys), nameof(ApiKeys.MicrosoftApiKey))]
	[InlineData(typeof(SpeechToTextServiceSettings), nameof(SpeechToTextServiceSettings.ApiKey))]
	[InlineData(typeof(SpeechToTextServiceSettings), nameof(SpeechToTextServiceSettings.BaseDomain))]
	[InlineData(typeof(AzureComputerVisionSettings), nameof(AzureComputerVisionSettings.ApiKey))]
	[InlineData(typeof(AzureComputerVisionSettings), nameof(AzureComputerVisionSettings.Endpoint))]
	[InlineData(typeof(MainWindowUiSettings), nameof(MainWindowUiSettings.WindowLocation))]
	[InlineData(typeof(MainWindowUiSettings), nameof(MainWindowUiSettings.WindowSize))]
	public void TheIssuesDenylist_IsMarked(Type type, string property)
	{
		Assert.NotNull(type.GetProperty(property)!.GetCustomAttribute<VoiceDeniedAttribute>());
	}

	[Fact]
	public void EveryValueTheEngineCannotHandle_IsDenied()
	{
		var unhandled = AllProperties()
			.Where(d => d.Kind == SettingKind.Unsupported && !d.IsDenied)
			.Select(d => $"{d.Property.DeclaringType!.Name}.{d.Name}")
			.ToList();

		Assert.True(unhandled.Count == 0, "Unsupported and not denied: " + string.Join(", ", unhandled));
	}

	[Fact]
	public void EveryNumberSetting_HasARange()
	{
		var unbounded = AllProperties()
			.Where(d => !d.IsDenied && d.Kind == SettingKind.Number && d.Range is null)
			.Select(d => $"{d.Property.DeclaringType!.Name}.{d.Name}")
			.ToList();

		Assert.True(unbounded.Count == 0, "No [SettingRange]: " + string.Join(", ", unbounded));
	}

	[Fact]
	public void EveryBuiltInShortcut_IsMarkedAsAShortcut_WithTheSameRegistration()
	{
		var settings = VoiceSettingsTestData.Create();
		var hotkeyTargets = SettingsCatalogWalker.Walk(settings)
			.Where(t => t.Kind == SettingTargetKind.Value && t.Descriptor.Hotkey is not null)
			.ToList();

		foreach (var spec in CoreHotkeys.All)
		{
			var target = Assert.Single(hotkeyTargets, t => SettingDisplayName.CoreHotkeyFor(t) == spec);
			Assert.Equal(spec.Registers, target.Descriptor.Hotkey!.Registers);
		}
	}

	[Fact]
	public void NothingDenied_AppearsInTheCatalogue_OrInTheValuesForEveryPath()
	{
		var settings = VoiceSettingsTestData.Create();
		var live = new FakeLiveSettingChoices();

		string catalogue = VoiceSettingsPromptJson.Catalogue(settings).ToString();

		// Every path the catalogue offers, plus every group and list item asked for whole,
		// which is where a key inside a speech service would slip through.
		var requested = SettingsCatalogWalker.Walk(settings).Select(t => t.Path.ToString()).ToList();
		requested.AddRange(new[]
		{
			"ApiKeys", "SpeechToTextSettings", "SpeechToTextSettings.Services[0]", "SpeechToTextSettings.Services[1]",
			"AzureComputerVisionSettings", "MainWindowUiSettings", "LlmSettings", "AudioSettings", "TextToSpeechSettings",
		});
		var result = VoiceSettingsPromptJson.CurrentValues(settings, requested, live);
		string values = result.ToString();

		// The "unavailable" part names the denied paths the model asked for, with a reason
		// and no value, so only the settings part is checked for denied names.
		string sentSettings = result["settings"]!.ToString();

		foreach (string secret in VoiceSettingsTestData.Secrets)
		{
			Assert.DoesNotContain(secret, catalogue);
			Assert.DoesNotContain(secret, values);
		}

		foreach (string deniedName in new[] { "ApiKey", "BaseDomain", "Endpoint", "WindowLocation", "WindowSize", "NextDueUtc" })
		{
			Assert.DoesNotContain(deniedName, catalogue);
			Assert.DoesNotContain(deniedName, sentSettings);
		}
	}

	[Theory]
	[InlineData("ApiKeys.OpenAiApiKey")]
	[InlineData("ApiKeys")]
	[InlineData("SpeechToTextSettings.Services[1].ApiKey")]
	[InlineData("SpeechToTextSettings.Services[1].BaseDomain")]
	[InlineData("AzureComputerVisionSettings.Endpoint")]
	public void AskingForADeniedPath_SaysWhyWithoutTheValue(string path)
	{
		var settings = VoiceSettingsTestData.Create();

		var result = VoiceSettingsPromptJson.CurrentValues(settings, new[] { path }, new FakeLiveSettingChoices());

		Assert.Empty((Newtonsoft.Json.Linq.JArray)result["settings"]!);
		var unavailable = Assert.Single((Newtonsoft.Json.Linq.JArray)result["unavailable"]!);
		Assert.False(string.IsNullOrWhiteSpace(unavailable.Value<string>("reason")));
		foreach (string secret in VoiceSettingsTestData.Secrets)
			Assert.DoesNotContain(secret, result.ToString());
	}

	/// <summary>Every property of every type reachable from <see cref="Settings"/>.</summary>
	private static IEnumerable<SettingDescriptor> AllProperties()
	{
		var seen = new HashSet<Type>();
		var pending = new Queue<Type>();
		pending.Enqueue(typeof(Settings));

		while (pending.Count > 0)
		{
			var type = pending.Dequeue();
			if (!seen.Add(type))
				continue;

			foreach (var descriptor in SettingDescriptor.PropertiesOf(type))
			{
				yield return descriptor;

				if (descriptor.Kind == SettingKind.Section)
					pending.Enqueue(descriptor.ValueType);
				else if (descriptor.Kind == SettingKind.List)
					pending.Enqueue(descriptor.ItemType!);
			}
		}
	}
}
