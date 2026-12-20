using CognitiveSupport;
using System;
using System.Collections.Generic;

namespace Mutation.Ui.Services;

/// <summary>
/// Owns the provider services that are built from the settings — the AI service, the OCR
/// service and the speech-to-text services — and rebuilds the ones whose settings changed
/// when <see cref="RefreshAll"/> is called after a save (issue #475).
/// <para>
/// Before this, the three were built once at startup, so a new API model, a changed speech
/// service or a new OCR timeout did nothing until Mutation was restarted. The main window
/// calls <see cref="RefreshAll"/> from the same place it re-applies every other live
/// setting, so any later way of changing settings only has to reach that one spot.
/// </para>
/// <para>
/// A service that cannot be built from the saved settings at startup does not stop Mutation
/// from starting (issue #480). A save can keep a value the service then refuses, such as a
/// Base domain that is not a web address, and before this the next launch closed with a
/// startup error. Now the speech list starts without the broken service, and the AI or OCR
/// service is replaced by a stand-in that explains the problem on each request.
/// <see cref="StartupIssues"/> lists each one so the main window can tell the user, and a
/// save that fixes the value builds the real service as usual.
/// </para>
/// </summary>
public sealed class LiveServiceRefresher
{
	internal const string LlmArea = "AI services";
	internal const string OcrArea = "OCR service";
	internal const string SpeechArea = "speech-to-text services";

	// The keys SettingsDialog uses for its pages.
	internal const string LlmSettingsPage = "llm";
	internal const string OcrSettingsPage = "ocr";
	internal const string SpeechSettingsPage = "speech";

	private readonly RebuildingServiceHolder<ILlmService> _llm;
	private readonly RebuildingServiceHolder<IOcrService> _ocr;
	private readonly RebuildingServiceHolder<IReadOnlyList<ISpeechToTextService>> _speech;
	private readonly List<ServiceStartupIssue> _startupIssues = new();

	public LiveServiceRefresher(Settings settings)
		: this(
			settings,
			LlmServiceFactory.Create,
			OcrServiceFactory.Create,
			SpeechToTextServiceFactory.Create,
			SpeechToTextServiceFactory.CreateSkippingFailures,
			ErrorLogger.LogError)
	{
	}

	/// <param name="buildSpeechSkippingFailures">
	/// Builds the speech services that can be built and reports each one left out. Used only
	/// when <paramref name="buildSpeech"/> fails at startup.
	/// </param>
	/// <param name="logError">Told about a build that failed, with the area's description as its source.</param>
	internal LiveServiceRefresher(
		Settings settings,
		Func<Settings, ILlmService> buildLlm,
		Func<Settings, IOcrService> buildOcr,
		Func<Settings, IReadOnlyList<ISpeechToTextService>> buildSpeech,
		Func<Settings, Action<SpeechToTextServiceSettings, Exception>, IReadOnlyList<ISpeechToTextService>> buildSpeechSkippingFailures,
		Action<string, Exception> logError)
	{
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(buildLlm);
		ArgumentNullException.ThrowIfNull(buildOcr);
		ArgumentNullException.ThrowIfNull(buildSpeech);
		ArgumentNullException.ThrowIfNull(buildSpeechSkippingFailures);
		ArgumentNullException.ThrowIfNull(logError);

		_llm = new RebuildingServiceHolder<ILlmService>(
			() => ServiceSettingsFingerprint.Llm(settings),
			() => buildLlm(settings),
			ex => logError(FailureSource(LlmArea), ex),
			ex =>
			{
				logError(StartupFailureSource(LlmArea), ex);
				string reason = Reason(ex);
				_startupIssues.Add(new ServiceStartupIssue($"AI services: {reason}", LlmSettingsPage));
				return new UnavailableLlmService(UnavailableMessage(LlmArea, reason));
			});
		_ocr = new RebuildingServiceHolder<IOcrService>(
			() => ServiceSettingsFingerprint.Ocr(settings),
			() => buildOcr(settings),
			ex => logError(FailureSource(OcrArea), ex),
			ex =>
			{
				logError(StartupFailureSource(OcrArea), ex);
				string reason = Reason(ex);
				_startupIssues.Add(new ServiceStartupIssue($"OCR service: {reason}", OcrSettingsPage));
				return new UnavailableOcrService(UnavailableMessage(OcrArea, reason));
			});
		_speech = new RebuildingServiceHolder<IReadOnlyList<ISpeechToTextService>>(
			() => ServiceSettingsFingerprint.SpeechToText(settings),
			() => buildSpeech(settings),
			ex => logError(FailureSource(SpeechArea), ex),
			ex => StartSpeechWithoutBrokenServices(settings, buildSpeechSkippingFailures, logError, ex));
	}

	// The speech list has no single stand-in: each service in it is built on its own, so the
	// ones that build are kept and only the broken ones are left out and reported.
	private IReadOnlyList<ISpeechToTextService> StartSpeechWithoutBrokenServices(
		Settings settings,
		Func<Settings, Action<SpeechToTextServiceSettings, Exception>, IReadOnlyList<ISpeechToTextService>> buildSpeechSkippingFailures,
		Action<string, Exception> logError,
		Exception firstFailure)
	{
		int issuesBefore = _startupIssues.Count;
		IReadOnlyList<ISpeechToTextService> services;
		try
		{
			services = buildSpeechSkippingFailures(settings, (service, ex) =>
			{
				string name = string.IsNullOrWhiteSpace(service.Name) ? "(no name)" : service.Name;
				logError(StartupFailureSource($"speech-to-text service \"{name}\""), ex);
				_startupIssues.Add(new ServiceStartupIssue($"Speech-to-text service \"{name}\": {Reason(ex)}", SpeechSettingsPage));
			});
		}
		catch (Exception ex)
		{
			logError(StartupFailureSource(SpeechArea), ex);
			services = Array.Empty<ISpeechToTextService>();
		}

		// The whole build failed but no single service did on its own; still say so.
		if (_startupIssues.Count == issuesBefore)
		{
			logError(StartupFailureSource(SpeechArea), firstFailure);
			_startupIssues.Add(new ServiceStartupIssue($"Speech-to-text services: {Reason(firstFailure)}", SpeechSettingsPage));
		}

		return services;
	}

	/// <summary>
	/// Each service that could not be built from the saved settings when Mutation started and
	/// is not in use; empty when everything started. Fixed at construction: a later save that
	/// repairs a service does not remove it from this list.
	/// </summary>
	public IReadOnlyList<ServiceStartupIssue> StartupIssues => _startupIssues;

	/// <summary>The AI service built from the latest settings. Read once per request.</summary>
	public ILlmService CurrentLlmService => _llm.Current;

	/// <summary>The OCR service built from the latest settings. Read once per request.</summary>
	public IOcrService CurrentOcrService => _ocr.Current;

	/// <summary>
	/// The speech-to-text services built from the latest settings, in the order the settings
	/// list them. The same list instance until a save changes them, so a caller can tell
	/// whether anything changed by comparing references.
	/// </summary>
	public IReadOnlyList<ISpeechToTextService> SpeechServices => _speech.Current;

	/// <summary>
	/// Rebuilds every service whose settings changed since it was built. Returns a short
	/// description of each one that could not be rebuilt and is still running on its old
	/// settings; empty when everything applied. The failures are already logged.
	/// </summary>
	public IReadOnlyList<string> RefreshAll()
	{
		var failed = new List<string>();
		if (_llm.Refresh() == ServiceRefreshOutcome.Failed)
			failed.Add(LlmArea);
		if (_speech.Refresh() == ServiceRefreshOutcome.Failed)
			failed.Add(SpeechArea);
		if (_ocr.Refresh() == ServiceRefreshOutcome.Failed)
			failed.Add(OcrArea);
		return failed;
	}

	private static string FailureSource(string area) => $"Applying saved settings to the {area} failed";

	private static string StartupFailureSource(string what) => $"Starting the {what} from the saved settings failed";

	// The exception's own text, except where it would mean nothing to the user. A web address
	// that is not valid is by far the likeliest case, and the runtime's wording for it ("The
	// format of the URI could not be determined") does not say which setting to look at.
	internal static string Reason(Exception ex)
	{
		if (ex is UriFormatException)
			return "a web address in its settings, such as Base domain or Endpoint, is not valid.";

		string message = ex.Message.Trim();
		if (message.Length == 0)
			return $"it could not be set up ({ex.GetType().Name}).";
		return message.EndsWith('.') ? message : message + ".";
	}

	private static string UnavailableMessage(string area, string reason) =>
		$"The {area} could not be started from your saved settings: {reason} " +
		"Open Settings, correct the value and save.";
}
