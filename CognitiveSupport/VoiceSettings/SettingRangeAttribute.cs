namespace CognitiveSupport.VoiceSettings;

/// <summary>
/// The smallest and largest value a number setting accepts, inclusive (issue #476). The
/// voice settings command sends the range to the AI model and refuses a value outside it.
/// The bounds match what the Settings dialog offers for the same setting.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class SettingRangeAttribute : Attribute
{
	public SettingRangeAttribute(double minimum, double maximum)
	{
		if (minimum > maximum)
			throw new ArgumentException("The minimum must not be greater than the maximum.", nameof(minimum));

		Minimum = minimum;
		Maximum = maximum;
	}

	public double Minimum { get; }

	public double Maximum { get; }
}
