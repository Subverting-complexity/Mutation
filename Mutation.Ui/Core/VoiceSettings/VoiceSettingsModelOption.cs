using System;
using CognitiveSupport;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// One entry in the <b>Voice settings command model</b> drop-down on the AI page. The saved
/// value is <see cref="Name"/>; the text shown, and read by a screen reader, marks the
/// default model, for example "chat-latest (default)" (issue #493).
/// </summary>
internal sealed record VoiceSettingsModelOption(string Name)
{
	public const string DefaultSuffix = " (default)";

	public bool IsDefault => string.Equals(Name, LlmSettings.DefaultModel, StringComparison.Ordinal);

	public override string ToString() => IsDefault ? Name + DefaultSuffix : Name;
}
