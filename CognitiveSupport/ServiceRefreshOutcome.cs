namespace CognitiveSupport;

/// <summary>What <see cref="RebuildingServiceHolder{T}.Refresh"/> did with a settings save.</summary>
public enum ServiceRefreshOutcome
{
	/// <summary>Nothing the service is built from changed, so the same instance stays in use.</summary>
	Unchanged,

	/// <summary>The settings it is built from changed, and a new instance replaced the old one.</summary>
	Rebuilt,

	/// <summary>
	/// The settings changed but building from them threw. The old instance stays in use, and
	/// the next refresh tries again.
	/// </summary>
	Failed,
}
