namespace CognitiveSupport.VoiceSettings;

/// <summary>
/// Marks the property that names one item of a settings list, such as a speech service's
/// <c>Name</c> (issue #476). The voice settings command shows that name beside the item's
/// index, so the AI model can tell the items apart, and uses it in the reasons it gives.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class VoiceItemNameAttribute : Attribute
{
	/// <param name="itemKind">What one item is called in a sentence, for example "speech service".</param>
	public VoiceItemNameAttribute(string itemKind)
	{
		ItemKind = itemKind;
	}

	public string ItemKind { get; }

	/// <summary>
	/// True when a new item must be given a name, because other settings point at items by
	/// name (the active speech service, a prompt's model).
	/// </summary>
	public bool Required { get; set; }
}
