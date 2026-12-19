namespace CognitiveSupport.VoiceSettings;

/// <summary>
/// Marks a setting that the voice settings command never sends to the AI model and never
/// changes (issue #476). An API key must not leave the machine in a prompt, and a service
/// address must not change by voice, because a wrong address could send the key to a
/// different server.
/// <para>
/// The mark lives on the settings model, not in a list inside the voice code, so a new
/// property sits beside its mark when someone adds it. A test fails when a property whose
/// name suggests a secret has no mark.
/// </para>
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class VoiceDeniedAttribute : Attribute
{
	/// <param name="reason">
	/// The plain-English sentence shown to the user when a change to this setting is
	/// refused, for example "API keys cannot be changed by voice."
	/// </param>
	public VoiceDeniedAttribute(string reason)
	{
		Reason = reason;
	}

	public string Reason { get; }

	public const string ApiKeyReason = "API keys cannot be changed by voice.";

	public const string AddressReason =
		"Service addresses cannot be changed by voice, because a wrong address could send your API key to a different server.";

	public const string WindowReason = "The size and position of the main window cannot be changed by voice.";

	public const string ManagedReason = "Mutation manages this value itself, so it cannot be changed by voice.";
}
