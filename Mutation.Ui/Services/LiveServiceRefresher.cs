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
/// </summary>
public sealed class LiveServiceRefresher
{
	internal const string LlmArea = "AI services";
	internal const string OcrArea = "OCR service";
	internal const string SpeechArea = "speech-to-text services";

	private readonly RebuildingServiceHolder<ILlmService> _llm;
	private readonly RebuildingServiceHolder<IOcrService> _ocr;
	private readonly RebuildingServiceHolder<IReadOnlyList<ISpeechToTextService>> _speech;

	public LiveServiceRefresher(Settings settings)
		: this(
			settings,
			LlmServiceFactory.Create,
			OcrServiceFactory.Create,
			SpeechToTextServiceFactory.Create,
			ErrorLogger.LogError)
	{
	}

	/// <param name="logError">Told about a rebuild that failed, with the area's description as its source.</param>
	internal LiveServiceRefresher(
		Settings settings,
		Func<Settings, ILlmService> buildLlm,
		Func<Settings, IOcrService> buildOcr,
		Func<Settings, IReadOnlyList<ISpeechToTextService>> buildSpeech,
		Action<string, Exception> logError)
	{
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(buildLlm);
		ArgumentNullException.ThrowIfNull(buildOcr);
		ArgumentNullException.ThrowIfNull(buildSpeech);
		ArgumentNullException.ThrowIfNull(logError);

		_llm = new RebuildingServiceHolder<ILlmService>(
			() => ServiceSettingsFingerprint.Llm(settings),
			() => buildLlm(settings),
			ex => logError(FailureSource(LlmArea), ex));
		_ocr = new RebuildingServiceHolder<IOcrService>(
			() => ServiceSettingsFingerprint.Ocr(settings),
			() => buildOcr(settings),
			ex => logError(FailureSource(OcrArea), ex));
		_speech = new RebuildingServiceHolder<IReadOnlyList<ISpeechToTextService>>(
			() => ServiceSettingsFingerprint.SpeechToText(settings),
			() => buildSpeech(settings),
			ex => logError(FailureSource(SpeechArea), ex));
	}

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
}
