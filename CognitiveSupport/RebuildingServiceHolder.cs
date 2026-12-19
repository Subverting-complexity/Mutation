namespace CognitiveSupport;

/// <summary>
/// Holds one service built from the settings, and builds a new one when the settings it
/// was built from change (issue #475).
/// <para>
/// The services that talk to the AI, speech-to-text and OCR providers take their keys,
/// models and timeouts in their constructors. They used to be built once at startup, so a
/// change saved in the Settings dialog did nothing until Mutation was restarted. This
/// rebuilds on a save instead of on every call: <see cref="Refresh"/> compares a text
/// fingerprint of the relevant settings with the one the current instance was built from,
/// and only builds when they differ. A prompt edit, a beep or a hotkey change therefore
/// costs nothing.
/// </para>
/// <para>
/// A request that is already running keeps the instance it started with, because callers
/// read <see cref="Current"/> once at the start of each call. The old instance is not
/// disposed for the same reason: a call may still be using it.
/// </para>
/// <para>
/// When a rebuild throws, the old instance stays in use and the failure goes to
/// <c>onBuildFailed</c>. The fingerprint is not advanced, so the next save tries again
/// rather than staying silently on the old settings for good. The first build, in the
/// constructor, is allowed to throw: there is no old instance to fall back on, and the
/// caller decides what a startup failure means.
/// </para>
/// </summary>
public sealed class RebuildingServiceHolder<T> where T : class
{
	private readonly Func<string> _fingerprint;
	private readonly Func<T> _build;
	private readonly Action<Exception> _onBuildFailed;
	private readonly object _gate = new();
	private volatile T _current;
	private string _builtFrom;

	/// <param name="fingerprint">Text that changes whenever the settings the service is built from change.</param>
	/// <param name="build">Builds a service from the current settings.</param>
	/// <param name="onBuildFailed">Told about a rebuild that threw. Not called for the first build.</param>
	public RebuildingServiceHolder(Func<string> fingerprint, Func<T> build, Action<Exception> onBuildFailed)
	{
		_fingerprint = fingerprint ?? throw new ArgumentNullException(nameof(fingerprint));
		_build = build ?? throw new ArgumentNullException(nameof(build));
		_onBuildFailed = onBuildFailed ?? throw new ArgumentNullException(nameof(onBuildFailed));

		// Taken before the build, so the fingerprint describes what the build actually read.
		_builtFrom = _fingerprint();
		_current = _build() ?? throw new InvalidOperationException("The service build returned no service.");
	}

	/// <summary>
	/// The service built from the most recent settings that built cleanly. Read it once per
	/// request and keep the reference for the whole request.
	/// </summary>
	public T Current => _current;

	/// <summary>
	/// Builds a new service when the settings it depends on have changed since the current
	/// one was built. Safe to call after every save.
	/// </summary>
	public ServiceRefreshOutcome Refresh()
	{
		lock (_gate)
		{
			string fingerprint = _fingerprint();
			if (string.Equals(fingerprint, _builtFrom, StringComparison.Ordinal))
				return ServiceRefreshOutcome.Unchanged;

			T rebuilt;
			try
			{
				rebuilt = _build() ?? throw new InvalidOperationException("The service build returned no service.");
			}
			catch (Exception ex)
			{
				_onBuildFailed(ex);
				return ServiceRefreshOutcome.Failed;
			}

			_current = rebuilt;
			_builtFrom = fingerprint;
			return ServiceRefreshOutcome.Rebuilt;
		}
	}
}
