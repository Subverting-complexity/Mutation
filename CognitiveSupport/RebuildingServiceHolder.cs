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
/// rather than staying silently on the old settings for good.
/// </para>
/// <para>
/// The first build, in the constructor, has no old instance to fall back on. Without a
/// <c>startupFallback</c> it is allowed to throw, and the caller decides what that means.
/// With one, a failed first build is not fatal (issue #480): the fallback's instance is used
/// instead and the failure is kept in <see cref="StartupFailure"/> so the caller can tell the
/// user. Before this, a value that a save had already refused (and kept on disk) stopped
/// Mutation from starting at all. The fingerprint is taken all the same, so an unrelated
/// save does not retry the same broken build and warn again, while a save that changes
/// those settings builds the real service.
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
		: this(fingerprint, build, onBuildFailed, startupFallback: null)
	{
	}

	/// <param name="fingerprint">Text that changes whenever the settings the service is built from change.</param>
	/// <param name="build">Builds a service from the current settings.</param>
	/// <param name="onBuildFailed">Told about a rebuild that threw. Not called for the first build.</param>
	/// <param name="startupFallback">
	/// Given the exception when the first build throws, and returns the instance to use until a
	/// later save builds the real one. Null lets the first build's exception propagate.
	/// </param>
	public RebuildingServiceHolder(
		Func<string> fingerprint,
		Func<T> build,
		Action<Exception> onBuildFailed,
		Func<Exception, T>? startupFallback)
	{
		_fingerprint = fingerprint ?? throw new ArgumentNullException(nameof(fingerprint));
		_build = build ?? throw new ArgumentNullException(nameof(build));
		_onBuildFailed = onBuildFailed ?? throw new ArgumentNullException(nameof(onBuildFailed));

		// Taken before the build, so the fingerprint describes what the build actually read.
		_builtFrom = _fingerprint();
		try
		{
			_current = BuildOrThrow();
		}
		catch (Exception ex) when (startupFallback is { } fallback)
		{
			StartupFailure = ex;
			_current = fallback(ex) ?? throw new InvalidOperationException("The startup fallback returned no service.", ex);
		}
	}

	/// <summary>
	/// Why the first build failed and the startup fallback is in use; null when the first build
	/// worked. Not cleared by a later rebuild: it describes how Mutation started.
	/// </summary>
	public Exception? StartupFailure { get; }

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
				rebuilt = BuildOrThrow();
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

	private T BuildOrThrow() =>
		_build() ?? throw new InvalidOperationException("The service build returned no service.");
}
