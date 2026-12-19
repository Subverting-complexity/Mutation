namespace CognitiveSupport.VoiceSettings;

/// <summary>
/// Marks a setting that may only hold one of a fixed set of options, and says where the
/// options come from (issue #476). The voice settings command sends those options to the
/// AI model and refuses any value that is not one of them.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class VoiceChoicesAttribute : Attribute
{
	public VoiceChoicesAttribute(VoiceChoiceSource source)
	{
		Source = source;
	}

	public VoiceChoiceSource Source { get; }
}
