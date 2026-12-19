namespace CognitiveSupport.VoiceSettings;

/// <summary>
/// Marks a list item setting that the voice settings command may fill in when it adds a new
/// item, but never change on an item that already exists (issue #476).
/// <para>
/// A speech service's provider is the case this exists for. The provider decides where the
/// service's own API key and address are used, so changing it on an existing service could
/// send that key to a different company's server: the same risk that denies the address
/// itself. A new service added by voice has no key or address of its own, so choosing its
/// provider is safe.
/// </para>
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class VoiceAddOnlyAttribute : Attribute
{
	/// <param name="reason">The plain-English sentence shown to the user when a change to an existing item is refused.</param>
	public VoiceAddOnlyAttribute(string reason)
	{
		Reason = reason;
	}

	public string Reason { get; }

	public const string SpeechProviderReason =
		"The provider of a speech service cannot be changed by voice, because its API key or address could then be sent to a different service. Add a new speech service instead.";
}
