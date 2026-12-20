using CognitiveSupport;
using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>Which AI model the voice settings command uses, and what the AI page offers (issue #478).</summary>
public class VoiceSettingsModelChoiceTests
{
	private static LlmSettings Llm(string? chosen) => new()
	{
		Models = new List<LlmModelConfig>
		{
			new("gpt-4.1", LlmProvider.OpenAI),
			new("claude-sonnet-4-6", LlmProvider.Anthropic),
			new("gpt-4.1", LlmProvider.OpenAI),
			new("  ", LlmProvider.OpenAI),
		},
		SettingsCommandModelName = chosen,
	};

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("a model that was deleted")]
	public void No_choice_or_a_model_that_is_gone_uses_the_default_model(string? chosen)
	{
		Assert.Equal(LlmSettings.DefaultModel, VoiceSettingsModelChoice.Resolve(Llm(chosen)));
	}

	[Fact]
	public void A_configured_choice_is_used()
	{
		Assert.Equal("claude-sonnet-4-6", VoiceSettingsModelChoice.Resolve(Llm("claude-sonnet-4-6")));
	}

	[Fact]
	public void The_drop_down_lists_each_configured_model_once_with_the_default_first()
	{
		Assert.Equal(
			new[] { LlmSettings.DefaultModel, "gpt-4.1", "claude-sonnet-4-6" },
			VoiceSettingsModelChoice.Options(Llm(null)));
	}

	[Fact]
	public void The_default_model_is_not_listed_twice_when_it_is_configured()
	{
		var llm = new LlmSettings { Models = new List<LlmModelConfig> { new(LlmSettings.DefaultModel, LlmProvider.OpenAI) } };

		Assert.Equal(new[] { LlmSettings.DefaultModel }, VoiceSettingsModelChoice.Options(llm));
	}
}

/// <summary>How each entry in the voice settings command model drop-down reads (issue #493).</summary>
public class VoiceSettingsModelOptionTests
{
	[Fact]
	public void The_default_model_is_marked_as_the_default()
	{
		var option = new VoiceSettingsModelOption(LlmSettings.DefaultModel);

		Assert.True(option.IsDefault);
		Assert.Equal(LlmSettings.DefaultModel + " (default)", option.ToString());
	}

	[Fact]
	public void Another_model_shows_its_name_only()
	{
		var option = new VoiceSettingsModelOption("gpt-4.1");

		Assert.False(option.IsDefault);
		Assert.Equal("gpt-4.1", option.ToString());
	}
}
