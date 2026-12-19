using CognitiveSupport;
using Mutation.Ui.Views.SettingsUi;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mutation.Ui.Services;

/// <summary>
/// Builds the AI service from the settings as they are now: one service per provider that
/// has both a key and at least one model, behind a <see cref="CompositeLlmService"/> that
/// routes each model to its provider.
/// <para>
/// Called at startup and again after every Settings save that changes a key, the timeout,
/// the retry count or the model list (issue #475), so it must not cache anything between
/// calls. Building the clients does no network work.
/// </para>
/// </summary>
public static class LlmServiceFactory
{
	public static ILlmService Create(Settings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		var llmSettings = settings.LlmSettings;
		string openAiKey = settings.ApiKeys?.OpenAiApiKey ?? string.Empty;
		string anthropicKey = settings.ApiKeys?.AnthropicApiKey ?? string.Empty;
		int timeoutSeconds = llmSettings?.TimeoutSeconds > 0 ? llmSettings.TimeoutSeconds : 60;
		int retryCount = llmSettings?.RetryCount ?? SettingsDefaults.Llm.RetryCount;
		if (retryCount < 0) retryCount = SettingsDefaults.Llm.RetryCount;
		var allModels = llmSettings?.Models ?? new List<LlmModelConfig>();

		var openAiModels = allModels.Where(m => m.Provider == LlmProvider.OpenAI).ToList();
		var anthropicModels = allModels.Where(m => m.Provider == LlmProvider.Anthropic).ToList();

		LlmService? openAiService = null;
		if (openAiModels.Any() && !string.IsNullOrEmpty(openAiKey) && openAiKey != SettingsDefaults.PlaceholderValue)
		{
			openAiService = new LlmService(openAiKey, openAiModels, timeoutSeconds, retryCount);
		}

		AnthropicLlmService? anthropicService = null;
		if (anthropicModels.Any() && !string.IsNullOrEmpty(anthropicKey) && anthropicKey != SettingsDefaults.PlaceholderValue)
		{
			anthropicService = new AnthropicLlmService(anthropicKey, anthropicModels, SharedHttp.CreateClient(), timeoutSeconds, retryCount);
		}

		var modelProviders = allModels
			.GroupBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
			.ToDictionary(g => g.Key, g => g.First().Provider, StringComparer.OrdinalIgnoreCase);

		return new CompositeLlmService(openAiService, anthropicService, modelProviders);
	}
}
